using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1251 (dy 2026-12-30 20:16: "하는 동안 글로벌 음성으로 들려야 되고, 사운드는 좀 더 성스러운 느낌으로 바꿔야 돼"): the hymn everyone in the match hears
    /// while a bishop prays, near or far. One voice at first, wordless; the men of a choir and a far bell join with the first step,
    /// the whole choir with the second; heard, a great chord. Ten seconds that go round, all three parts over the same four chords
    /// (D, A, B minor, G), sung by voices made in code in a cathedral made in code. No words, no real prayer.
    /// </summary>
    public sealed partial class PawnRushSkillFx
    {
        static bool PrWide(PrSnd id) => id == PrSnd.Hymn || id == PrSnd.HymnMen || id == PrSnd.HymnChoir || id == PrSnd.Glory || id == PrSnd.Sermon;

        // ---------------------------------------------------------------- heard by all

        AudioSource[] prChant;
        readonly float[] prChantVol = new float[3];
        bool prChantCut;

        /// <summary>One hymn however many pray at once (two of them would be a muddle): as far as the furthest of them has got.</summary>
        void PrChantStep(float dt)
        {
            int step = -1;
            float near = 0f, late = 0f;
            foreach (var b in prBishops.Values)
            {
                var p = b.who;
                if (p == null || p.bodies == null || !p.Praying) continue;
                step = Mathf.Max(step, p.PrayedStep);
                near = Mathf.Max(near, PrNear(PrAt(p, BodyId.Head), 45f));
                var n = p.PawnRushSkills != null ? p.PawnRushSkills.pray : null;
                if (n != null) late = Mathf.Max(late, Mathf.Clamp01((p.PrayedFor - n.two) / Mathf.Max(0.1f, n.three - n.two)));
            }
            bool on = step >= 0 && !hush;
            if (prChant == null)
            {
                if (!on || SwordLook) return;
                var parts = new[] { PrClip(PrSnd.Hymn), PrClip(PrSnd.HymnMen), PrClip(PrSnd.HymnChoir) };
                if (parts[0] == null || parts[1] == null || parts[2] == null) return;   // (still being made)
                prChant = new AudioSource[3];
                double at = AudioSettings.dspTime + 0.05;
                for (int i = 0; i < 3; i++)
                {
                    var src = prChant[i] = root.gameObject.AddComponent<AudioSource>();
                    src.playOnAwake = false;
                    src.spatialBlend = 0f;
                    src.loop = true;
                    src.clip = parts[i];
                    src.volume = prChantVol[i] = 0f;
                    src.PlayScheduled(at);
                }
            }
            if (on) prChantCut = false;
            bool any = false;
            for (int i = 0; i < 3; i++)
            {
                bool sings = on && step >= i;
                prChantVol[i] = Mathf.MoveTowards(prChantVol[i], sings ? 1f : 0f, dt * (sings ? i == 0 ? 2.5f : 0.7f : prChantCut ? 7f : 1.2f));
                float level = i == 0 ? 0.9f - 0.15f * prChantVol[2] : i == 1 ? 0.62f : 0.42f + 0.4f * late;
                // (Everyone hears him wherever he is; near by he is only louder.)
                if (prChant[i] != null) prChant[i].volume = PrVolume(level * prChantVol[i] * (0.6f + 0.4f * near));
                any |= prChantVol[i] > 0f;
            }
            if (on || any) return;
            foreach (var src in prChant) if (src != null) Destroy(src);
            prChant = null;
        }

        // ---------------------------------------------------------------- the singers

        struct PrTone { public float at, len, midi; public Vowel v; public PrTone(float at, float len, float midi, Vowel v) { this.at = at; this.len = len; this.midi = midi; this.v = v; } }

        static float PrHz(float midi) => 440f * (float)Math.Pow(2.0, (midi - 69.0) / 12.0);

        const int PrRound = 1024;   // one turn of a singer's tone

        /// <summary>One turn of a voice on a note: a throat's buzz, every harmonic as loud as the vowel lets it be.</summary>
        static float[] PrThroat(float hz, Vowel v, float size, float dark, float[] phase)
        {
            var d = new float[PrRound + 1];
            int most = Math.Min(phase.Length - 1, (int)(PrRate * 0.42f / hz));
            float sum = 0f;
            for (int h = 1; h <= most; h++)
            {
                float x = hz * h;
                float A(float centre, float wide) { float q = (x - centre * size) / wide; return 1f / (1f + q * q); }
                float a = (A(v.a, 95f) + 0.5f * A(v.b, 120f) + 0.2f * A(v.c, 190f) + 0.1f * A(3500f, 320f) + 0.03f) / (float)Math.Pow(h, dark);
                sum += a * a;
                for (int i = 0; i <= PrRound; i++) d[i] += a * PSin(PrTau * ((i / (float)PrRound * h + phase[h]) % 1f));
            }
            float k = 1f / (float)Math.Sqrt(Math.Max(1e-6f, sum * 0.5f));
            for (int i = 0; i <= PrRound; i++) d[i] *= k;
            return d;
        }

        /// <summary>A singer: his line, the notes sung into one another, with a breath where the line says so; a vibrato that comes in
        /// on a held note, and never quite in tune.</summary>
        static void PrSingLine(float[] l, float[] r, PrTone[] line, float size, float gain, float pan, int seed, float dark = 0.9f, bool buzz = false, float slide = 0.07f)
        {
            var dice = new System.Random(seed);
            float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
            var phase = new float[41];
            for (int h = 1; h < phase.Length; h++) phase[h] = buzz ? 0f : R(0f, 1f);
            var throat = new float[line.Length][];
            for (int i = 0; i < line.Length; i++) throat[i] = PrThroat(PrHz(line[i].midi), line[i].v, size, dark, phase);
            float off = 1f + R(-0.0035f, 0.0035f), rate = R(4.7f, 5.7f), deep = R(0.004f, 0.0075f), start = R(0f, 6f), late = R(0f, 0.035f), wander = R(0.3f, 0.6f);
            float left = gain * (float)Math.Sqrt(0.5f - 0.5f * pan), right = gain * (float)Math.Sqrt(0.5f + 0.5f * pan);
            double at = R(0f, 1f);
            for (int i = 0; i < line.Length; i++)
            {
                var n = line[i];
                bool joined = i > 0 && line[i - 1].at + line[i - 1].len > n.at - 0.02f, goes = i + 1 < line.Length && line[i + 1].at < n.at + n.len + 0.02f;
                float hz = PrHz(n.midi) * off, from = joined ? PrHz(line[i - 1].midi) * off : hz * 0.985f;
                int s0 = (int)((n.at + late) * PrRate), s1 = Math.Min(l.Length, (int)((n.at + n.len + (goes ? late : 0f)) * PrRate));
                float[] a = joined ? throat[i - 1] : throat[i], b = throat[i];
                for (int s = s0; s < s1; s++)
                {
                    float t = (s - s0) / (float)PrRate, whole = (s1 - s0) / (float)PrRate, k = P01(t / slide);
                    k = k * k * (3f - 2f * k);
                    float shake = deep * P01((t - 0.25f) * 2.2f) * PSin(PrTau * rate * (s / (float)PrRate) + start) + 0.0016f * PSin(PrTau * wander * (s / (float)PrRate) + start * 2f);
                    at += (from + (hz - from) * k) * (1f + shake) / PrRate;
                    if (at >= 1.0) at -= 1.0;
                    double x = at * PrRound;
                    int q = (int)x;
                    float u = (float)(x - q), va = a[q] + (a[q + 1] - a[q]) * u, vb = b[q] + (b[q + 1] - b[q]) * u, v = va + (vb - va) * k;
                    // The swell of a held note, the attack and the breath.
                    float env = (joined ? 1f : P01(t / 0.16f)) * (goes ? 1f : P01((whole - t) / 0.2f)) * (0.82f + 0.18f * PSin(Mathf.PI * P01(t / Math.Max(0.2f, whole))));
                    v *= env * (1f + 9f * shake);
                    l[s] += v * left;
                    r[s] += v * right;
                }
            }
        }

        /// <summary>A soft organ pipe under the voices.</summary>
        static void PrPipe(float[] l, float[] r, float at, float len, float hz, float gain)
        {
            int s0 = (int)(at * PrRate), s1 = Math.Min(l.Length, (int)((at + len) * PrRate));
            for (int s = s0; s < s1; s++)
            {
                float t = (s - s0) / (float)PrRate, w = PrTau * hz * t;
                float v = gain * P01(t / 0.12f) * P01((len - t) / 0.12f) * (PSin(w) + 0.5f * PSin(2f * w + 0.4f) + 0.22f * PSin(3f * w + 1f) + 0.16f * PSin(4f * w + 2f) + 0.05f * PSin(6f * w));
                l[s] += v;
                r[s] += v * 0.96f;
            }
        }

        static void PrToll(float[] l, float[] r, float at, float f0, float gain, float seconds)
        {
            float[] ratio = { 0.5f, 1f, 1.19f, 1.5f, 2f, 2.51f, 3.01f, 4.07f }, loud = { 0.5f, 0.8f, 0.5f, 0.35f, 1f, 0.35f, 0.3f, 0.18f }, fade = { 0.8f, 1.1f, 1.4f, 1.8f, 2f, 2.9f, 3.6f, 5f };
            int s0 = (int)(at * PrRate), s1 = Math.Min(l.Length, (int)((at + seconds) * PrRate));
            for (int s = s0; s < s1; s++)
            {
                float t = (s - s0) / (float)PrRate, v = 0f;
                for (int i = 0; i < ratio.Length; i++) v += loud[i] * PExp(-t * fade[i]) * PSin(PrTau * f0 * ratio[i] * t);
                v *= gain * P01(t * 300f) * P01((seconds - t) * 3f);
                l[s] += v * 0.8f;
                r[s] += v;
            }
        }

        /// <summary>A cathedral: both sides through eight long echoes and four short ones, about four seconds to die away. A part that
        /// goes round is sent through twice, so that its end rings on into its beginning. Out: left and right in turns.</summary>
        static float[] PrHall(float[] l, float[] r, float dry, float wet, float ring, bool round)
        {
            int[] comb = { 1116, 1188, 1277, 1356, 1422, 1491, 1557, 1617 }, pass = { 556, 441, 341, 225 };
            var two = new float[l.Length * 2];
            for (int side = 0; side < 2; side++)
            {
                var x = side == 0 ? l : r;
                var line = new float[comb.Length][];
                var back = new float[comb.Length];
                var low = new float[comb.Length];
                var at = new int[comb.Length];
                for (int i = 0; i < comb.Length; i++)
                {
                    int len = (comb[i] + side * 23) * PrRate / 44100 * 2;
                    line[i] = new float[len];
                    back[i] = (float)Math.Pow(10.0, -3.0 * len / (PrRate * ring));
                }
                var ap = new float[pass.Length][];
                var apAt = new int[pass.Length];
                for (int i = 0; i < pass.Length; i++) ap[i] = new float[(pass[i] + side * 23) * PrRate / 44100 * 2];
                var pre = new float[(int)(0.028f * PrRate)];
                int preAt = 0;
                for (int go = round ? 0 : 1; go < 2; go++)
                    for (int s = 0; s < x.Length; s++)
                    {
                        float into = pre[preAt] * 0.12f;
                        pre[preAt] = x[s];
                        if (++preAt == pre.Length) preAt = 0;
                        float y = 0f;
                        for (int i = 0; i < line.Length; i++)
                        {
                            float o = line[i][at[i]];
                            low[i] = o + (low[i] - o) * 0.28f;
                            line[i][at[i]] = into + low[i] * back[i];
                            if (++at[i] == line[i].Length) at[i] = 0;
                            y += o;
                        }
                        for (int i = 0; i < ap.Length; i++)
                        {
                            float o = ap[i][apAt[i]], v = y + o * 0.5f;
                            ap[i][apAt[i]] = v;
                            y = o - v * 0.5f;
                            if (++apAt[i] == ap[i].Length) apAt[i] = 0;
                        }
                        if (go == 1) two[s * 2 + side] = x[s] * dry + y * wet;
                    }
            }
            float m = 1e-5f;
            foreach (float v in two) m = Math.Max(m, Math.Abs(v));
            for (int i = 0; i < two.Length; i++) two[i] *= 0.92f / m;
            return two;
        }

        // The four chords, two and a half seconds each: the men's three notes, the choir's four.
        static readonly float[][] prMen = { new[] { 50f, 57f, 62f }, new[] { 49f, 57f, 61f }, new[] { 47f, 54f, 62f }, new[] { 43f, 50f, 59f } };
        static readonly float[][] prAll = { new[] { 66f, 69f, 74f, 78f }, new[] { 64f, 69f, 73f, 76f }, new[] { 66f, 71f, 74f, 78f }, new[] { 67f, 71f, 74f, 79f } };

        static float[] PrHymn(PrSnd id)
        {
            const float Long = 10f, Bar = 2.5f;
            if (id == PrSnd.Cloth)
            {
                // A mat shaken out - two flaps - and its slap on the floor, running out.
                var flap = PrBand(1f, 91, t => 700f + 900f * PSin(Mathf.PI * P01(t / 0.5f)), 0.9f, t => 1f);
                return PrLevel(PrFill(1f, t =>
                {
                    float g = PExp(-Sq((t - 0.1f) / 0.05f)) * 0.8f + PExp(-Sq((t - 0.24f) / 0.045f)) + (t > 0.36f ? 0.55f * P01((t - 0.36f) * 30f) * P01((0.72f - t) * 4f) * (0.6f + 0.4f * PSin(PrTau * 26f * t)) : 0f);
                    return flap[Math.Min(flap.Length - 1, (int)(t * PrRate))] * g + (t > 0.33f ? 0.8f * PSin(PrTau * 88f * (t - 0.33f)) * PExp(-(t - 0.33f) * 20f) : 0f);
                }), 0.8f);
            }
            bool glory = id == PrSnd.Glory;
            int count = (int)((glory ? 7.5f : Long) * PrRate);
            float[] l = new float[count], r = new float[count];
            switch (id)
            {
                case PrSnd.Hymn:
                {
                    // His own voice: an arch of twelve notes, a breath after every two bars.
                    var line = new[]
                    {
                        new PrTone(0.04f, 0.62f, 50f, VowO), new PrTone(0.66f, 0.44f, 52f, VowO), new PrTone(1.1f, 1.4f, 54f, VowA),
                        new PrTone(2.5f, 0.62f, 52f, VowA), new PrTone(3.12f, 0.44f, 54f, VowE), new PrTone(3.56f, 1.3f, 57f, VowA),
                        new PrTone(5.04f, 0.98f, 59f, VowA), new PrTone(6.02f, 0.5f, 57f, VowA), new PrTone(6.52f, 0.98f, 54f, VowO),
                        new PrTone(7.5f, 0.76f, 55f, VowO), new PrTone(8.26f, 0.5f, 54f, VowO), new PrTone(8.76f, 1.05f, 52f, VowU),
                    };
                    PrSingLine(l, r, line, 0.94f, 1f, 0f, 7, 0.72f, true, 0.09f);
                    PrSingLine(l, r, line, 0.98f, 0.22f, 0.35f, 8, 0.8f, false, 0.1f);
                    return PrHall(l, r, 0.62f, 0.75f, 3.6f, true);
                }
                case PrSnd.HymnMen:
                    for (int v = 0; v < 3; v++)
                        for (int k = 0; k < 3; k++)
                            PrSingLine(l, r, PrChords(prMen, v, k % 2 == 0 ? VowO : VowU, Bar), 0.92f + 0.05f * k, v == 0 ? 0.42f : 0.34f, (k - 1) * 0.7f, 20 + v * 5 + k, 0.85f);
                    for (int c = 0; c < 4; c++)
                    {
                        PrPipe(l, r, c * Bar, Bar, PrHz(prMen[c][0]), 0.16f);
                        PrPipe(l, r, c * Bar, Bar, PrHz(prMen[c][0] - 12f), 0.14f);
                    }
                    PrToll(l, r, 0.02f, PrHz(62f), 0.3f, 4.6f);
                    PrToll(l, r, 5f, PrHz(59f), 0.26f, 4.6f);
                    return PrHall(l, r, 0.45f, 0.95f, 4f, true);
                case PrSnd.HymnChoir:
                    for (int v = 0; v < 4; v++)
                        for (int k = 0; k < 3; k++)
                            PrSingLine(l, r, PrChords(prAll, v, k == 1 ? VowO : VowA, Bar), 1.12f + 0.04f * k, 0.3f - 0.03f * v, (k - 1) * 0.8f + (v % 2 == 0 ? 0.1f : -0.1f), 60 + v * 5 + k, 0.95f);
                    for (int c = 0; c < 4; c++)
                        for (int v = 0; v < 3; v++) PrPipe(l, r, c * Bar, Bar, PrHz(prAll[c][v]), 0.07f);
                    return PrHall(l, r, 0.4f, 1f, 4.2f, true);
                default:
                {
                    // The great chord: every voice from the bass up, swelling, the organ full, bells running up over it.
                    float[] all = { 38f, 50f, 57f, 62f, 66f, 69f, 74f, 78f, 81f };
                    for (int v = 0; v < all.Length; v++)
                        for (int k = 0; k < 2; k++)
                            PrSingLine(l, r, new[] { new PrTone(0.02f + 0.02f * v, 0.7f, all[v] - (v > 2 ? 2f : 0f), VowO), new PrTone(0.72f + 0.02f * v, 2.9f, all[v], VowA) }, v < 4 ? 0.95f : 1.14f, 0.3f - 0.012f * v, (k - 0.5f) * 1.3f, 120 + v * 3 + k, 0.8f, false, 0.12f);
                    foreach (float m in new[] { 38f, 50f, 57f, 62f, 66f, 69f, 74f }) PrPipe(l, r, 0.02f, 3.5f, PrHz(m), 0.12f);
                    float[] run = { 74f, 78f, 81f, 86f, 90f, 93f };
                    for (int i = 0; i < run.Length; i++) PrToll(l, r, 0.7f + i * 0.13f, PrHz(run[i]) * 0.5f, 0.2f, 3.2f);
                    PrToll(l, r, 0.02f, PrHz(50f), 0.55f, 5f);
                    return PrHall(l, r, 0.5f, 0.95f, 4.4f, false);
                }
            }
        }

        // ---------------------------------------------------------------- the sermon

        /// <summary>When each "블라" of the sermon starts (s); one sentence, the throat cleared (RagdollPawn.SermonCough), another.</summary>
        static readonly float[] PrSermonWords = { 0.22f, 0.56f, 0.9f, 1.2f, 1.5f, 1.84f, 3.08f, 3.42f, 3.74f, 4.04f, 4.34f, 4.68f };

        /// <summary>An old priest who has given this sermon a thousand times: "블라 블라 블라…", low, slow, all on one tone through
        /// the nose, sinking at the end of each sentence; "어흠!" in the middle; in his own empty church. Quiet on purpose.</summary>
        static float[] PrSermon()
        {
            const float Long = 5.7f;
            var d = new float[(int)(Long * PrRate)];
            Vowel eu = new Vowel(340f, 1250f, 2250f), el = new Vowel(330f, 980f, 2500f), la = new Vowel(680f, 1080f, 2350f), hum = new Vowel(260f, 900f, 2100f);
            var words = PrSermonWords;
            float End(int i) => i == 5 ? 2.36f : i == words.Length - 1 ? 5.45f : words[i + 1];
            int Word(float t) { int i = -1; while (i + 1 < words.Length && t >= words[i + 1]) i++; return i; }
            float Note(float t)
            {
                // The reciting tone; a small lift on every third word, the last one of a sentence slides down.
                int i = Word(t);
                float into = i < 0 ? 0f : t - words[i], f = 101f;
                if (t > RagdollPawn.SermonCough - 0.05f && t < 3f) f = 118f - 40f * P01((t - RagdollPawn.SermonCough) / 0.5f);
                else if (i == 5 || i == words.Length - 1) f = 98f - 21f * P01(into / 0.55f);
                else if (i >= 0 && i % 3 == 1) f = 101f + 9f * PSin(Mathf.PI * P01(into / 0.3f));
                return f * (1f + 0.012f * PSin(PrTau * 4.1f * t) + 0.006f * PSin(PrTau * 27f * t));   // (old, a little shaky)
            }
            Vowel Mouth(float t)
            {
                if (t > RagdollPawn.SermonCough - 0.05f && t < 3f) return t < RagdollPawn.SermonCough + 0.2f ? la : PrMix(eu, hum, (t - RagdollPawn.SermonCough - 0.3f) / 0.1f);
                int i = Word(t);
                if (i < 0) return hum;
                float x = t - words[i];
                return x < 0.045f ? hum : x < 0.1f ? PrMix(hum, eu, (x - 0.045f) / 0.03f) : x < 0.16f ? PrMix(eu, el, (x - 0.1f) / 0.03f) : PrMix(el, la, (x - 0.16f) / 0.05f);
            }
            float Level(float t)
            {
                float c = t - RagdollPawn.SermonCough;
                if (c > -0.05f && t < 3f) return c < 0f ? 0f : c < 0.2f ? 0.8f * P01(c * 60f) * P01((0.2f - c) * 20f) : c < 0.27f ? 0f : 0.62f * P01((c - 0.27f) * 26f) * P01((0.56f - c) * 7f);
                int i = Word(t);
                if (i < 0) return 0f;
                float x = t - words[i], left = End(i) - t;
                bool last = i == 5 || i == words.Length - 1;
                float syllable = x < 0.045f ? 0.12f : x < 0.1f ? 0.62f * P01((x - 0.045f) * 60f) : x < 0.16f ? 0.45f : P01(0.45f + (x - 0.16f) * 12f);
                return syllable * P01(left * (last ? 2.6f : 14f)) * (last ? 0.95f : i % 3 == 1 ? 1f : 0.86f);
            }
            PrVoice(d, Note, Mouth, Level, 0.95f);
            // Breath in it, and the rasp of the throat being cleared.
            var air = PrBand(Long, 131, t => 1100f, 0.8f, t =>
            {
                float c = t - RagdollPawn.SermonCough;
                return 0.05f * Level(t) + (c > -0.02f && c < 0.24f ? 0.34f * P01((c + 0.02f) * 30f) * P01((0.24f - c) * 12f) : 0f);
            });
            PrLevel(d, 1f);
            for (int i = 0; i < d.Length && i < air.Length; i++) d[i] += air[i];
            // Dull: nothing bright left in the voice.
            float low = 0f, lower = 0f;
            for (int i = 0; i < d.Length; i++) { low += (d[i] - low) * 0.42f; lower += (low - lower) * 0.62f; d[i] = lower; }
            return PrHall(d, (float[])d.Clone(), 0.85f, 0.42f, 2.2f, false);
        }

        static PrTone[] PrChords(float[][] chords, int voice, Vowel v, float bar)
        {
            var line = new PrTone[chords.Length];
            // (A breath at the end: where the round closes nobody sings, only the hall.)
            for (int i = 0; i < line.Length; i++) line[i] = new PrTone(i * bar + (i == 0 ? 0.03f : 0f), bar - (i == 0 ? 0.03f : i == line.Length - 1 ? 0.12f : 0f), chords[i][voice], v);
            return line;
        }
    }
}
