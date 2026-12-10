using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// What happens when: the preview's effects replayed from the manifest, the things code draws itself (the halo's soft
    /// glow, candle flames, the beams that meet in an X overhead, the bolt, the double halo of the dance's fourth round),
    /// the sounds, and what the face does. Times are seconds into the performance (EMOTE_SCRIPTS_BISHOP §7).
    /// </summary>
    public sealed partial class BishopEmotePlayer
    {
        struct Cue { public float at; public Action act; }

        readonly List<Cue> cues = new List<Cue>();
        readonly HashSet<string> sounds = new HashSet<string>();
        int round;          // which round of the dance a repeated cue fires in
        float firing;       // the exact time of the cue being fired

        /// <summary>Every sound this emote's cues ask for (names in Resources/Emotes/Sfx).</summary>
        public IEnumerable<string> CueSounds => sounds;

        void At(float t, Action act) => cues.Add(new Cue { at = t, act = act });

        void Play(float t, string name, float level = 1f, float pitch = 1f)
        {
            sounds.Add("bishop_" + name);
            At(t, () => Sound?.Invoke("bishop_" + name, level * Loudness, pitch, HeadCentre));
        }

        /// <summary>After three rounds the dance quietens: high bells carry far.</summary>
        float Loudness => Info.loop && round >= 3 ? 0.5f : 1f;

        /// <summary>One-off emotes fire each cue once. The dance repeats the cues of its second round
        /// [open + round, open + 2 round) every round after it.</summary>
        void RunCues(float from, float to)
        {
            if (!Info.loop)
            {
                foreach (var c in cues)
                    if (c.at > from && c.at <= to) { firing = c.at; c.act(); }
                return;
            }
            float second = Info.open + Info.length, third = second + Info.length;
            foreach (var c in cues)
            {
                if (c.at < second)
                {
                    if (c.at > from && c.at <= to) { round = 0; firing = c.at; c.act(); }
                }
                else if (c.at < third)
                {
                    for (int r = 0; c.at + r * Info.length <= to; r++)
                        if (c.at + r * Info.length > from) { round = r + 1; firing = c.at + r * Info.length; c.act(); }
                }
            }
        }

        void BuildCues()
        {
            foreach (var e in data.Effects)
            {
                BishopEmoteData.Fx line = e;
                At(Moment(line.first), () => Replay(line));
            }
            foreach (var p in data.Paths)
            {
                BishopEmoteData.Path path = p;
                At(Moment(path.first), () => Fall(path));
            }
            foreach (var halo in halos)
            {
                Renderer r = halo;
                At(0.001f, () => HaloGlow(r));
            }
            switch (Id)
            {
                case BishopEmoteId.Glide: GlideCues(); break;
                case BishopEmoteId.Taunt: TauntCues(); break;
                case BishopEmoteId.Dance: DanceCues(); break;
                case BishopEmoteId.Spill: SpillCues(); break;
                case BishopEmoteId.Fury: FuryCues(); break;
            }
            cues.Sort((a, b) => a.at.CompareTo(b.at));
        }

        /// <summary>The emote time of a manifest frame; the very first frame still fires.</summary>
        static float Moment(int frame) => Mathf.Max(0.001f, (frame - 1) / 30f - BishopEmoteCatalog.ClipLead);

        // ------------------------------------------------------------------ the preview's effects, drawn again

        static readonly Regex
            SilentKind = new Regex("^(Sweat[A-F]Rim|Excl[A-Z](Dot|EdgeBar|EdgeDot)|HuuRim\\d+|Beam\\d+|BeamCore\\d+|Bolt.*|Candle\\dFlame(In)?)$"),
            ZapKind = new Regex("^(Zap|HaloCrackle|BodyZap|TipZap|TipZapIn)\\d+$"),
            StrokeKind = new Regex("^(Flick|Flinch|HaloOn|RollArc|SetDown|Slip|TableGone|TableUp|Tok|Startle|HaloOff|HaloPop|CoinGone|SpinArc|Sweep|Swish|Unroll|Light|Shoo|Relight|Tak|Ttadak|Pisik|Strike)\\d+$|^Ray\\d+_\\d+$|^Fall\\d+_\\d+$"),
            PuffKind = new Regex("^(Puff|Huu|SighA|SighB|BeadSmoke|RainPuff|CloudGone|PisikDrop)\\d+$|^Candle\\dSmoke\\d+$"),
            RingKind = new Regex("^(Clash\\d+|StrikeRing)$"),
            SweatKind = new Regex("^Sweat[A-F]$"),
            ShineKind = new Regex("^Sweat[A-F]Shine$"),
            BangKind = new Regex("^Excl[A-Z]Bar$"),
            ChipKind = new Regex("^(HaloShard|Flip)\\d+$"),
            GlowKind = new Regex("^(CloudFlash\\d+|BeamBead\\d+_\\d+)$");

        void Replay(in BishopEmoteData.Fx e)
        {
            string name = e.name;
            float life = Mathf.Max(2, e.last - e.first + 1) / 30f;
            Vector3 p0 = At(e.from), p1 = At(e.middle), p2 = At(e.to);
            float s0 = e.sizeFrom * W, s1 = e.sizeMiddle * W, s2 = e.sizeTo * W;
            Color c = e.color;
            c.a = 1f;
            if (SilentKind.IsMatch(name)) return;
            if (ZapKind.IsMatch(name))
                Zap(p1, Mathf.Max(s1, 0.06f * W), c, life);
            else if (StrokeKind.IsMatch(name))
                Stroke(c, life, p0, p1, p2, s0, s1, s2);
            else if (PuffKind.IsMatch(name))
            {
                // breaths pass in front of the face: smaller and see-through there
                bool breath = name.StartsWith("Sigh", StringComparison.Ordinal) || name.StartsWith("Huu", StringComparison.Ordinal);
                float k = breath ? 0.55f : 1f;
                Follow(PawnEmoteFx.Shape.Ball, new Color(c.r, c.g, c.b, breath ? 0.45f : 0.8f), false, life, p0, p1, p2, s0 * k, s1 * k, s2 * k, 0.55f);
            }
            else if (name == "GroundRing")
            {
                var b = Follow(PawnEmoteFx.Shape.Ring, new Color(c.r, c.g, c.b, 0.85f), true, life, p0, p1, p2, s0, s1, s2, 0.5f);
                b.facing = Quaternion.identity;
            }
            else if (RingKind.IsMatch(name))
                Follow(PawnEmoteFx.Shape.Ring, c, true, life, p0, p1, p2, s0, s1, s2, 0.6f).update += Upright;
            else if (SweatKind.IsMatch(name))
            {
                // a drop: a heart upside down is round below and pointed above
                var b = Follow(PawnEmoteFx.Shape.Heart, c, false, life, p0, p1, p2, s0 * 0.95f, s1 * 0.95f, s2 * 0.7f, 0.85f);
                b.billboard = true;
                b.roll = 180f;
                b.stretch = new Vector3(0.8f, 1.15f, 1f);
            }
            else if (ShineKind.IsMatch(name))
                Follow(PawnEmoteFx.Shape.Ball, new Color(1f, 1f, 1f, 0.9f), false, life, p0, p1, p2, s0 * 0.7f, s1 * 0.7f, s2 * 0.6f, 0.85f);
            else if (BangKind.IsMatch(name))
                Follow(PawnEmoteFx.Shape.Bang, c, false, life, p0, p1, p2, s0 * 1.5f, s1 * 1.5f, s2 * 1.5f, 0.85f).billboard = true;
            else if (ChipKind.IsMatch(name))
                Chip(c, life, p0, p1, p2, Mathf.Max(s1, 0.03f * W));
            else if (GlowKind.IsMatch(name))
                Follow(PawnEmoteFx.Shape.Ball, new Color(c.r, c.g, c.b, 0.4f), true, life, p0, p1, p2, s0 * 0.7f, s1 * 0.7f, s2 * 0.7f, 0.5f);
            else
            {
                // everything else is a glint: a four-point star that pops, turns and goes out
                var b = Follow(PawnEmoteFx.Shape.Spark, c, true, life, p0, p1, p2, s0 * 1.1f, s1 * 1.1f, s2 * 1.1f, 0.8f);
                b.billboard = true;
                b.roll = -14f;
                b.spin = 40f / life;
            }
        }

        /// <summary>Turns a flat ring (it lies in its XZ plane) to stand facing the camera.</summary>
        void Upright(PawnEmoteFx.Bit b, float age)
        {
            if (eye != null) b.t.rotation = eye.transform.rotation * Quaternion.Euler(-90f, 0f, 0f);
        }

        /// <summary>A shape that goes through the preview piece's start, middle and end, at its sizes.</summary>
        PawnEmoteFx.Bit Follow(PawnEmoteFx.Shape shape, Color color, bool additive, float life, Vector3 p0, Vector3 p1, Vector3 p2,
                               float s0, float s1, float s2, float fadeFrom)
        {
            var b = fx.Spawn(shape, firing, p0, color, life, Mathf.Max(0.001f, s0), additive);
            b.fadeFrom = fadeFrom;
            b.popIn = 0f;
            Vector3 control = p1 * 2f - (p0 + p2) * 0.5f;      // a curve through the middle point
            b.update = (bit, age) =>
            {
                float k = Mathf.Clamp01(age / bit.life), m = 1f - k;
                bit.t.position = p0 * (m * m) + control * (2f * m * k) + p2 * (k * k);
                float size = k < 0.5f ? Mathf.Lerp(s0, s1, k * 2f) : Mathf.Lerp(s1, s2, k * 2f - 1f);
                bit.t.localScale = bit.stretch * Mathf.Max(0f, size);
            };
            return b;
        }

        /// <summary>A short line that runs out from where it burst, lying along the way it goes.</summary>
        void Stroke(Color color, float life, Vector3 p0, Vector3 p1, Vector3 p2, float s0, float s1, float s2)
        {
            Vector3 away = p2 - p0;
            bool still = away.magnitude < 0.03f * W;
            var b = Follow(PawnEmoteFx.Shape.Quad, color, false, life, p0, p1, p2, s0, s1, s2, 0.75f);
            b.billboard = false;
            b.stretch = new Vector3(0.16f, 1f, 1f);
            var follow = b.update;
            b.update = (bit, age) =>
            {
                follow(bit, age);
                if (eye == null) return;
                Transform cam = eye.transform;
                float roll = 0f;
                if (!still)
                {
                    float x = Vector3.Dot(away, cam.right), y = Vector3.Dot(away, cam.up);
                    if (x * x + y * y > 1e-8f) roll = -Mathf.Atan2(x, y) * Mathf.Rad2Deg;
                }
                bit.t.rotation = cam.rotation * Quaternion.Euler(0f, 0f, roll);
            };
        }

        void Chip(Color color, float life, Vector3 p0, Vector3 p1, Vector3 p2, float size)
        {
            var b = fx.Spawn(PawnEmoteFx.Shape.Cube, firing, p0, color, life, size, false);
            b.fadeFrom = 0.75f;
            b.popIn = 0f;
            Vector3 control = p1 * 2f - (p0 + p2) * 0.5f;
            Vector3 axis = new Vector3(fx.Range(-1f, 1f), fx.Range(-1f, 1f), fx.Range(-1f, 1f)).normalized;
            float spin = fx.Range(500f, 1100f), phase = fx.Range(0f, 360f);
            b.update = (bit, age) =>
            {
                float k = Mathf.Clamp01(age / bit.life), m = 1f - k;
                bit.t.position = p0 * (m * m) + control * (2f * m * k) + p2 * (k * k);
                bit.t.rotation = Quaternion.AngleAxis(phase + spin * age, axis);
                bit.t.localScale = new Vector3(0.35f, 1f, 0.2f) * size;
            };
        }

        /// <summary>One falling thing along its whole flight in the preview: the dance's notes, the burnt book's ash.</summary>
        void Fall(BishopEmoteData.Path path)
        {
            int n = path.at.Length;
            var at = new Vector3[n];
            for (int i = 0; i < n; i++) at[i] = At(path.at[i]);
            float life = Mathf.Max(2, path.last - path.first + 1) / 30f;
            bool note = Id == BishopEmoteId.Dance;
            int twice = note && round >= 3 ? 2 : 1;      // from the fourth round twice as many notes
            for (int copy = 0; copy < twice; copy++)
            {
                Vector3 shift = copy == 0 ? Vector3.zero : new Vector3(fx.Range(-0.3f, 0.3f), fx.Range(0.05f, 0.2f), fx.Range(-0.3f, 0.3f)) * W;
                var b = fx.Spawn(note ? PawnEmoteFx.Shape.Note : PawnEmoteFx.Shape.Cube, firing, at[0] + shift, path.color, life, Mathf.Max(0.001f, path.size[0] * W), false);
                b.fadeFrom = 0.85f;
                b.popIn = 0f;
                b.billboard = note;
                float phase = fx.Range(0f, 360f);
                b.update = (bit, age) =>
                {
                    float k = Mathf.Clamp(age * 15f, 0f, n - 1);      // a sample every second frame
                    int i = Mathf.Min((int)k, Mathf.Max(0, n - 2)), j = Mathf.Min(i + 1, n - 1);
                    float w = k - i;
                    bit.t.position = Vector3.Lerp(at[i], at[j], w) + shift;
                    float size = Mathf.Lerp(path.size[i], path.size[j], w) * W;
                    if (note)
                    {
                        if (eye != null) bit.t.rotation = eye.transform.rotation * Quaternion.Euler(0f, 0f, Mathf.Sin(age * 5f + phase) * 16f);
                        bit.t.localScale = Vector3.one * size;
                    }
                    else
                    {
                        bit.t.rotation = Quaternion.Euler(age * 240f + phase, age * 170f, phase);
                        bit.t.localScale = new Vector3(1f, 0.25f, 0.8f) * size;
                    }
                };
            }
        }

        // ------------------------------------------------------------------ what code draws itself

        bool Drawn => model != null && model.activeSelf;

        static Color Clear(Color c) { c.a = 0f; return c; }

        /// <summary>A soft ring of light that stays on a halo while it shows.</summary>
        void HaloGlow(Renderer halo)
        {
            Color c = HaloColour(halo.name);
            if (halo.name.EndsWith("dark", StringComparison.Ordinal)) c = new Color(0.85f, 0.05f, 0.12f, 1f);
            for (int layer = 0; layer < 2; layer++)
            {
                float wide = layer == 0 ? 1.25f : 1.6f, strength = layer == 0 ? 0.32f : 0.14f;
                var b = fx.Spawn(PawnEmoteFx.Shape.Ring, firing, halo.bounds.center, Clear(c), 100000f, 0.4f * W, true);
                b.popIn = 0f;
                b.fadeFrom = 1f;
                b.update = (bit, age) =>
                {
                    bool on = Drawn && halo != null && halo.enabled;
                    Color now = c;
                    now.a = on ? strength * (0.85f + 0.15f * Mathf.Sin(age * 7f)) : 0f;
                    bit.color = now;
                    if (!on) return;
                    Transform t = halo.transform;
                    bit.t.position = halo.bounds.center;
                    // a level ring as wide as the halo (its radius in the preview is 0.17)
                    float size = 0.34f * wide * W * Mathf.Clamp(t.lossyScale.x / Mathf.Max(1e-4f, root.lossyScale.x), 0.2f, 2f);
                    bit.t.rotation = Quaternion.identity;
                    bit.t.localScale = Vector3.one * size;
                };
            }
        }

        /// <summary>A flat strip from one point to another, turned to the camera. <paramref name="span"/> moves its ends
        /// every frame.</summary>
        PawnEmoteFx.Bit Strip(Color color, bool additive, float born, float life, float width, Func<float, (Vector3 from, Vector3 to, float alpha)> span)
        {
            var first = span(0f);
            var b = fx.Spawn(PawnEmoteFx.Shape.Quad, born, first.from, Clear(color), life, width, additive);
            b.popIn = 0f;
            b.fadeFrom = 1f;
            b.billboard = false;
            b.update = (bit, age) =>
            {
                var s = span(age);
                Vector3 along = s.to - s.from;
                float length = along.magnitude;
                Color c = color;
                c.a = Drawn && length > 1e-4f ? color.a * s.alpha : 0f;
                bit.color = c;
                if (length <= 1e-4f) return;
                Vector3 middle = (s.from + s.to) * 0.5f, up = along / length;
                Vector3 toward = eye != null ? eye.transform.position - middle : Vector3.forward;
                Vector3 normal = Vector3.ProjectOnPlane(toward, up);
                if (normal.sqrMagnitude < 1e-6f) normal = Vector3.forward;
                bit.t.position = middle;
                bit.t.rotation = Quaternion.LookRotation(-normal.normalized, up);
                bit.t.localScale = new Vector3(width, length, 1f);
            };
            return b;
        }

        /// <summary>A little jagged spark of electricity.</summary>
        void Zap(Vector3 at, float size, Color color, float life)
        {
            var points = new Vector3[4];
            Vector3 right = eye != null ? eye.transform.right : Vector3.right;
            Vector3 slope = (right * fx.Range(-1f, 1f) + Vector3.up * fx.Range(-1f, 1f)).normalized;
            Vector3 aside = Vector3.Cross(slope, eye != null ? eye.transform.forward : Vector3.forward).normalized;
            for (int i = 0; i < 4; i++)
                points[i] = at + slope * ((i / 3f - 0.5f) * size) + aside * ((i % 2 == 0 ? -0.16f : 0.16f) * size);
            for (int i = 0; i < 3; i++)
            {
                Vector3 a = points[i], z = points[i + 1];
                Strip(color, true, firing, life, size * 0.09f, age => (a, z, age % 0.1f < 0.07f ? 1f : 0.35f));
            }
        }

        static float Hash(float x) => Mathf.Repeat(Mathf.Sin(x * 127.1f) * 43758.55f, 1f) - 0.5f;

        /// <summary>The bolt from the storm cloud onto the bead on the bishop's own head. Only the bishop flashes (its
        /// material), never the screen.</summary>
        void Bolt(float from, float until)
        {
            Vector3 top = new Vector3(0.02f, -0.06f, 2.36f), bead = new Vector3(-0.02f, 0.03f, 1.60f);
            Color[] colours = { new Color(1f, 0.62f, 0.05f, 0.85f), new Color(1f, 0.88f, 0.25f, 1f), new Color(1f, 0.99f, 0.86f, 1f) };
            float[] widths = { 0.12f, 0.075f, 0.032f };
            const int pieces = 5;
            for (int layer = 0; layer < 3; layer++)
                for (int i = 0; i < pieces; i++)
                {
                    int k = i;
                    Strip(colours[layer], layer == 0, from, until - from, widths[layer] * W, age =>
                    {
                        float step = Mathf.Floor(age * 15f);
                        Vector3 Point(int n)
                        {
                            Vector3 p = Vector3.Lerp(top, bead, n / (float)pieces);
                            if (n > 0 && n < pieces) p += new Vector3(Hash(step * 7f + n) * 0.30f + (n % 2 == 0 ? 0.07f : -0.07f), Hash(step * 3f + n * 5f) * 0.12f, 0f);
                            return At(p);
                        }
                        return (Point(k), Point(k + 1), age % 0.13f < 0.095f ? 1f : 0.45f);
                    });
                }
            var glow = fx.Spawn(PawnEmoteFx.Shape.Ball, from, At(bead), new Color(1f, 0.9f, 0.45f, 0.5f), until - from + 0.08f, 0.34f * W, true);
            glow.popIn = 0f;
            glow.fadeFrom = 0.6f;
        }

        /// <summary>A candle's flame: two flickering drops and the light round them.</summary>
        void Flame(Vector3 wick, float from, float until, int seed)
        {
            Vector3 at = At(wick);
            for (int layer = 0; layer < 3; layer++)
            {
                int k = layer;
                Color c = k == 0 ? new Color(1f, 0.46f, 0.05f, 0.95f) : k == 1 ? new Color(1f, 0.86f, 0.32f, 1f) : new Color(1f, 0.55f, 0.12f, 0.22f);
                var b = fx.Spawn(k == 2 ? PawnEmoteFx.Shape.Ball : PawnEmoteFx.Shape.Heart, from, at, c, until - from, 0.05f * W, k == 2);
                b.billboard = k != 2;
                b.popIn = 0.12f;
                b.fadeFrom = 0.95f;
                b.update = (bit, age) =>
                {
                    float wave = Mathf.Sin(age * 23f + seed) * 0.5f + Mathf.Sin(age * 37f + seed * 3f) * 0.5f;
                    float grow = Mathf.Clamp01(age / 0.12f);
                    Color now = c;
                    now.a = Drawn ? c.a : 0f;
                    bit.color = now;
                    if (k == 2)
                    {
                        bit.t.position = at + Vector3.up * (0.03f * W);
                        bit.t.localScale = Vector3.one * ((0.23f + 0.02f * wave) * W * grow);
                        return;
                    }
                    float tall = (k == 0 ? 0.13f : 0.075f) * (1f + 0.18f * wave) * W * grow;
                    bit.t.position = at + Vector3.up * (tall * 0.42f);
                    if (eye != null) bit.t.rotation = eye.transform.rotation * Quaternion.Euler(0f, 0f, 180f + wave * 9f);
                    bit.t.localScale = new Vector3(tall * 0.62f, tall, 1f);
                };
            }
        }

        /// <summary>A second, wider halo turning the other way above the bishop (the dance from its fourth round).</summary>
        void DoubleHalo(float until)
        {
            var main = halos.Find(h => h != null && h.name.EndsWith("gold", StringComparison.Ordinal));
            if (main == null) return;
            for (int i = 0; i < 26; i++)
            {
                float angle = i / 26f * Mathf.PI * 2f;
                var b = fx.Spawn(PawnEmoteFx.Shape.Ball, firing, main.bounds.center, new Color(1f, 0.82f, 0.28f, 1f), until, 0.035f * W, false);
                b.popIn = 0.2f;
                b.fadeFrom = 0.92f;
                b.update = (bit, age) =>
                {
                    Color c = new Color(1f, 0.82f, 0.28f, Drawn && main.enabled ? 1f : 0f);
                    bit.color = c;
                    float a = angle - age * 2.6f;
                    Vector3 offset = new Vector3(Mathf.Cos(a), 0.12f * Mathf.Cos(a + 0.6f), Mathf.Sin(a)) * (0.25f * W);
                    bit.t.position = main.bounds.center + offset;
                    bit.t.localScale = Vector3.one * (0.035f * W * (i % 2 == 0 ? 1.25f : 0.8f));
                };
            }
        }

        // ------------------------------------------------------------------ the sounds and the rest, per emote

        void GlideCues()
        {
            Play(0.55f, "bell_ding", 0.75f);
            Play(1.10f, "cute_slide", 0.7f);
            Play(2.00f, "cute_slide", 0.5f, 0.92f);
            Play(2.60f, "cute_slide", 0.7f, 1.08f);
            Play(3.45f, "cute_slide", 0.5f, 0.98f);
            Play(4.05f, "rub", 0.75f);
            Play(4.90f, "bell_double", 0.75f);
        }

        void TauntCues()
        {
            Play(0.22f, "bell_long", 0.8f);
            Play(1.14f, "table", 0.85f);
            Play(1.55f, "tok", 0.75f, 0.85f);
            Play(2.12f, "tok", 0.9f, 1.2f);
            Play(2.20f, "roll", 0.7f);
            Play(2.80f, "blow", 0.75f);
            Play(3.42f, "rub", 0.7f);
            Play(3.50f, "string", 0.8f);
            Play(3.90f, "string", 0.8f, 0.94f);
            Play(3.55f, "zap", 0.55f);
            Play(4.30f, "zap", 0.4f, 1.15f);
            Play(4.66f, "bell_ding", 0.7f, 1.1f);
            Play(4.92f, "tok", 0.85f, 1.05f);
            Play(5.42f, "table", 0.4f, 1.25f);
        }

        void DanceCues()
        {
            Play(0.27f, "pop", 0.8f);
            Play(0.62f, "shimmer", 0.55f);
            for (int r = 0; r < 2; r++)
            {
                // just past the round's edge: a cue sitting exactly on it could count as the round before and never repeat
                float t = Info.open + r * Info.length + 0.005f;
                Play(t + 0.00f, "handbell", 0.8f, 0.79f);
                Play(t + 0.60f, "handbell", 0.75f, 1.06f);
                Play(t + 1.20f, "handbell", 0.8f, 0.79f);
                Play(t + 2.00f, "handbell", 0.75f, 0.79f);
                Play(t + 2.20f, "handbell", 0.7f, 1.06f);
                Play(t + 2.40f, "jingle", 0.75f);
                Play(t + 3.60f, "clash", 0.85f);
                Play(t + 4.22f, "ring", 0.6f);
            }
            // from the fourth round the halo doubles
            At(Info.open + Info.length + 0.01f, () => { if (round >= 3) DoubleHalo(Info.length + 0.05f); });
        }

        void SpillCues()
        {
            Play(0.12f, "boing", 0.7f);
            Play(0.14f, "bell_drop", 0.85f);
            Play(0.66f, "tok", 0.8f);
            Play(1.06f, "swish", 0.6f);
            Play(1.56f, "tok", 0.55f, 1.3f);
            Play(1.76f, "tok", 0.55f, 1.4f);
            Play(1.92f, "paper", 0.6f, 1.15f);
            Play(2.05f, "swish", 0.6f, 1.15f);
            Play(2.50f, "spill", 0.95f);
            Play(2.75f, "coins", 0.85f);
            Play(2.95f, "keys", 0.75f);
            Play(3.22f, "paper", 0.75f);
            Play(4.08f, "bell_long", 0.4f, 0.92f);
            Play(4.36f, "sweep", 0.7f);
            Play(4.74f, "sweep", 0.7f, 1.08f);
            Play(5.16f, "coin_roll", 0.9f);
            Play(5.24f, "sigh_small", 0.75f);
            Play(5.72f, "fizzle", 0.4f, 1.2f);
        }

        void FuryCues()
        {
            Play(0.06f, "sigh_long", 0.85f);
            Play(0.82f, "fizzle", 0.75f);
            Play(1.36f, "bell_deep", 0.85f);
            for (int i = 0; i < 4; i++) Play(1.46f + i * 0.10f, "flame", 0.5f, 0.94f + 0.05f * i);
            Play(1.86f, "pages", 0.75f);
            Play(2.52f, "book_slam", 0.9f);
            Play(2.76f, "thunder", 0.85f);
            Play(3.50f, "lightning", 1f);
            Play(3.70f, "halo_pop", 0.8f);
            Play(4.06f, "zap", 0.7f);
            Play(4.38f, "zap", 0.55f, 1.12f);
            Play(4.22f, "rain", 0.65f);
            Play(4.66f, "static", 0.7f);
            Play(4.80f, "sigh_long", 0.7f, 1.08f);
            Play(5.16f, "swish", 0.55f, 1.2f);
            Play(5.36f, "swish", 0.55f, 1.3f);

            At(3.49f, () => Bolt(3.50f, 3.84f));
            // the candles: each flame from when it is lit until the bolt blows them out, and its beam up to the X
            var wicks = new List<BishopEmoteData.Fx>();
            BishopEmoteData.Fx cross = default;
            float beamsFrom = -1f, beamsTo = -1f;
            foreach (var e in data.Effects)
            {
                if (e.name.StartsWith("Candle", StringComparison.Ordinal) && e.name.EndsWith("Flame", StringComparison.Ordinal)) wicks.Add(e);
                if (e.name == "CrossStar") cross = e;
                if (e.name == "Beam0") { beamsFrom = Moment(e.first); beamsTo = Moment(e.last + 1); }
            }
            for (int i = 0; i < wicks.Count; i++)
            {
                BishopEmoteData.Fx w = wicks[i];
                int seed = i * 11 + 3;
                Vector3 wick = w.middle;
                At(Moment(w.first), () => Flame(wick, Moment(w.first), Moment(w.last + 1), seed));
                if (beamsFrom < 0f || cross.name == null) continue;
                Vector3 low = wick + new Vector3(0f, 0f, 0.1f), meet = cross.from;
                Vector3 high = low + (meet - low).normalized * 1.78f;      // on past the crossing, into the cloud
                At(beamsFrom, () =>
                {
                    Vector3 a = At(low), z = At(high);
                    float life = beamsTo - beamsFrom;
                    Strip(new Color(1f, 0.55f, 0.06f, 0.55f), true, beamsFrom, life, 0.055f * W,
                          age => (a, Vector3.Lerp(a, z, Mathf.Clamp01(age / 0.32f)), 1f));
                    Strip(new Color(1f, 0.9f, 0.5f, 0.9f), true, beamsFrom, life, 0.022f * W,
                          age => (a, Vector3.Lerp(a, z, Mathf.Clamp01(age / 0.32f)), 1f));
                });
            }
        }

        // ------------------------------------------------------------------ what the face does

        static FacePose Calm => new FacePose { openL = 1f, openR = 1f, size = 1f, star = 1f, cheek = 1f };

        /// <summary>A sly side glance: lids half down, looking across.</summary>
        static FacePose Sly(float across = 0.016f, float lids = 0.55f) =>
            new FacePose { openL = lids, openR = lids, size = 1f, slant = 10f, look = new Vector2(across, -0.002f), star = 1f, cheek = 1f };

        static FacePose Shut(float slant = 0f) => new FacePose { openL = 0.1f, openR = 0.1f, size = 1f, slant = slant, star = 1f, cheek = 1f };

        static FacePose Startled => new FacePose { openL = 1.15f, openR = 1.15f, size = 1.3f, slant = -6f, star = 0.6f, cheek = 1f };

        /// <summary>Looking up, all innocence.</summary>
        static FacePose Innocent => new FacePose { openL = 1.05f, openR = 1.05f, size = 1.05f, slant = -12f, look = new Vector2(-0.006f, 0.016f), star = 1.35f, cheek = 1.1f };

        static FacePose Gleeful => new FacePose { openL = 0.32f, openR = 0.32f, size = 1.1f, slant = -16f, star = 1f, cheek = 1.35f };

        static FacePose Angry => new FacePose { openL = 0.75f, openR = 0.75f, size = 1.08f, slant = 22f, look = new Vector2(0f, 0.004f), star = 0.8f, cheek = 1f };

        static FacePose Weary => new FacePose { openL = 0.35f, openR = 0.35f, size = 1f, slant = -10f, look = new Vector2(0f, -0.012f), star = 0.7f, cheek = 1f };

        static FacePose Dazed => new FacePose { openL = 1.1f, openR = 0.55f, size = 1.1f, slant = 0f, cross = 1f, star = 0.5f, cheek = 1f };

        FacePose FaceAt(float t)
        {
            switch (Id)
            {
                case BishopEmoteId.Glide:
                    return Track(t, (0f, Calm), (0.4f, Sly()), (1.0f, Sly(-0.018f)), (2.45f, Sly(0.018f)), (3.95f, Sly(0.01f, 0.45f)),
                                 (4.45f, Gleeful), (4.95f, Sly(-0.016f)), (5.6f, Calm));
                case BishopEmoteId.Taunt:
                    return Track(t, (0f, Calm), (0.25f, Innocent), (0.9f, Sly()), (2.0f, Sly(0.006f, 0.45f)), (2.75f, Shut(8f)),
                                 (2.98f, Sly(-0.016f)), (3.45f, Gleeful), (4.22f, Innocent), (4.48f, Startled), (4.68f, Innocent),
                                 (5.1f, Sly(0.018f)), (5.7f, Calm));
                case BishopEmoteId.Dance:
                {
                    if (t < Info.open) return Track(t, (0f, Calm), (0.25f, Startled), (0.6f, Sly()), (Info.open, Gleeful));
                    float u = (t - Info.open) % Info.length;
                    return Track(u, (0f, Gleeful), (0.6f, Sly(-0.016f, 0.6f)), (1.2f, Sly(0.016f, 0.6f)), (1.85f, Gleeful), (2.45f, Shut(-8f)),
                                 (3.5f, Startled), (3.75f, Gleeful), (4.2f, Sly(0.018f)), (4.75f, Gleeful));
                }
                case BishopEmoteId.Spill:
                    return Track(t, (0f, Calm), (0.12f, Startled), (0.9f, Sly(0.02f, 1f)), (1.15f, Innocent), (1.6f, Startled),
                                 (2.45f, Shut(-14f)), (2.8f, Startled), (3.55f, Startled), (3.98f, Innocent), (4.6f, Sly(-0.018f, 0.8f)),
                                 (4.95f, Innocent), (5.2f, Weary), (5.38f, Sly(0.02f, 0.9f)), (5.55f, Sly(-0.02f, 0.5f)), (5.9f, Calm));
                default:
                    return Track(t, (0f, Weary), (0.4f, Shut(-10f)), (0.95f, Weary), (1.35f, Angry), (2.5f, Angry),
                                 (2.9f, new FacePose { openL = 1.1f, openR = 1.1f, size = 1.15f, slant = 24f, look = new Vector2(0f, 0.012f), star = 1f, cheek = 1f }),
                                 (3.48f, Startled), (3.6f, Shut(20f)), (3.95f, Dazed), (4.6f, Dazed), (4.85f, Weary), (5.15f, Sly(-0.006f, 0.5f)),
                                 (5.8f, Calm));
            }
        }

        /// <summary>The pose at <paramref name="t"/>: each key is held until the next one, eased over 0.12 s.</summary>
        static FacePose Track(float t, params (float at, FacePose pose)[] keys)
        {
            var now = keys[0].pose;
            for (int i = 1; i < keys.Length; i++)
            {
                if (t < keys[i].at) break;
                now = FacePose.Lerp(now, keys[i].pose, Mathf.Clamp01((t - keys[i].at) / 0.12f));
            }
            return now;
        }
    }
}
