using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1251: the prayer's sounds that need a church or a throat: the mat, the solemn "아멘" in the echo of a cathedral made in code, the
    /// sermon. (The hymn that everyone heard while he prayed is gone: dy 2026-12-30 22:08, "차징 소리가 너무 노래다. 좀 안 웃기고 너무 과한 것
    /// 같아". He speaks for himself now: PrayerSpeech, PawnRushSkillFx.PrayerPlea.cs.) No real prayer.
    /// </summary>
    public sealed partial class PawnRushSkillFx
    {
        /// <summary>Made for both ears (PrHall).</summary>
        static bool PrWide(PrSnd id) => id == PrSnd.Amen || id == PrSnd.Sermon || id == PrSnd.Grace || id == PrSnd.Ahem;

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

        /// <summary>A mat shaken out - two flaps - and its slap on the floor, running out.</summary>
        static float[] PrMatFlap()
        {
            var flap = PrBand(1f, 91, t => 700f + 900f * PSin(Mathf.PI * P01(t / 0.5f)), 0.9f, t => 1f);
            return PrLevel(PrFill(1f, t =>
            {
                float g = PExp(-Sq((t - 0.1f) / 0.05f)) * 0.8f + PExp(-Sq((t - 0.24f) / 0.045f)) + (t > 0.36f ? 0.55f * P01((t - 0.36f) * 30f) * P01((0.72f - t) * 4f) * (0.6f + 0.4f * PSin(PrTau * 26f * t)) : 0f);
                return flap[Math.Min(flap.Length - 1, (int)(t * PrRate))] * g + (t > 0.33f ? 0.8f * PSin(PrTau * 88f * (t - 0.33f)) * PExp(-(t - 0.33f) * 20f) : 0f);
            }), 0.8f);
        }

        /// <summary>"아~멘.": his voice, dry till now, all at once in the echo of a great church.</summary>
        static float[] PrAmen()
        {
            var dry = PrayerSpeech.Amen();
            int n = dry.Length + (int)(3.2f * PrRate);
            float[] l = new float[n], r = new float[n];
            for (int i = 0; i < dry.Length; i++) l[i] = r[i] = dry[i];
            return PrHall(l, r, 0.8f, 0.85f, 3.8f, false);
        }

        // ---------------------------------------------------------------- the sermon

        /// <summary>When each "블라" of the sermon starts (s); one sentence, the throat cleared (RagdollPawn.SermonCough), another; and
        /// from the thirteenth his conclusion (RagdollPawn.SermonHot), faster and faster till the last "어흠!!".</summary>
        static readonly float[] PrSermonWords =
        {
            0.22f, 0.56f, 0.9f, 1.2f, 1.5f, 1.84f, 3.08f, 3.42f, 3.74f, 4.04f, 4.34f, 4.68f,
            5.62f, 5.9f, 6.16f, 6.4f, 6.62f, 6.82f, 7f, 7.16f, 7.31f, 7.45f, 7.58f, 7.7f,
        };
        const int PrSermonHot = 12;

        /// <summary>An old priest who has given this sermon a thousand times: "블라 블라 블라…", low, slow, all on one tone through
        /// the nose, sinking at the end of each sentence; "어흠!" in the middle; then he works himself up. In his own empty church.</summary>
        static float[] PrSermon()
        {
            const float Long = 8.1f;
            var d = new float[(int)(Long * PrRate)];
            Vowel eu = new Vowel(340f, 1250f, 2250f), el = new Vowel(330f, 980f, 2500f), la = new Vowel(680f, 1080f, 2350f), hum = new Vowel(260f, 900f, 2100f);
            var words = PrSermonWords;
            float End(int i) => i == 5 ? 2.36f : i == 11 ? 5.4f : i == words.Length - 1 ? 7.9f : words[i + 1];
            float Climb(float t) => P01((t - words[PrSermonHot]) / 2f);
            // (Said faster, each syllable is shorter.)
            float Quick(int i) => i < PrSermonHot ? 1f : 0.3f / Math.Max(0.1f, End(i) - words[i]);
            int Word(float t) { int i = -1; while (i + 1 < words.Length && t >= words[i + 1]) i++; return i; }
            float Note(float t)
            {
                // The reciting tone; a small lift on every third word, the last one of a sentence slides down.
                int i = Word(t);
                float into = i < 0 ? 0f : t - words[i], f = 101f;
                if (t > RagdollPawn.SermonCough - 0.05f && t < 3f) f = 118f - 40f * P01((t - RagdollPawn.SermonCough) / 0.5f);
                else if (i == 5 || i == 11) f = 98f - 21f * P01(into / 0.55f);
                else if (i >= PrSermonHot) f = 104f + 46f * Climb(t) + (i % 3 == 1 ? 12f : 4f) * PSin(Mathf.PI * P01(into * Quick(i) / 0.3f));
                else if (i >= 0 && i % 3 == 1) f = 101f + 9f * PSin(Mathf.PI * P01(into / 0.3f));
                return f * (1f + 0.012f * PSin(PrTau * 4.1f * t) + 0.006f * PSin(PrTau * 27f * t));   // (old, a little shaky)
            }
            Vowel Mouth(float t)
            {
                if (t > RagdollPawn.SermonCough - 0.05f && t < 3f) return t < RagdollPawn.SermonCough + 0.2f ? la : PrMix(eu, hum, (t - RagdollPawn.SermonCough - 0.3f) / 0.1f);
                int i = Word(t);
                if (i < 0) return hum;
                float x = (t - words[i]) * Quick(i);
                return x < 0.045f ? hum : x < 0.1f ? PrMix(hum, eu, (x - 0.045f) / 0.03f) : x < 0.16f ? PrMix(eu, el, (x - 0.1f) / 0.03f) : PrMix(el, la, (x - 0.16f) / 0.05f);
            }
            float Level(float t)
            {
                float c = t - RagdollPawn.SermonCough;
                if (c > -0.05f && t < 3f) return c < 0f ? 0f : c < 0.2f ? 0.8f * P01(c * 60f) * P01((0.2f - c) * 20f) : c < 0.27f ? 0f : 0.62f * P01((c - 0.27f) * 26f) * P01((0.56f - c) * 7f);
                int i = Word(t);
                if (i < 0) return 0f;
                float x = (t - words[i]) * Quick(i), left = End(i) - t;
                bool last = i == 5 || i == 11;
                float syllable = x < 0.045f ? 0.12f : x < 0.1f ? 0.62f * P01((x - 0.045f) * 60f) : x < 0.16f ? 0.45f : P01(0.45f + (x - 0.16f) * 12f);
                return syllable * P01(left * (last ? 2.6f : i < PrSermonHot ? 14f : 30f)) * (last ? 0.95f : i % 3 == 1 ? 1f : 0.86f) * (i < PrSermonHot ? 1f : 1f + 0.4f * Climb(t));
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
    }
}
