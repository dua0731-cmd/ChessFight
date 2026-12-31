using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1251: the prayer's sounds that need a church or a throat: the mat, all that he prays, the "아멘", in the echo of a cathedral
    /// made in code. No hymn (dy 2026-12-30 22:08: "차징 소리가 너무 노래다") and no comedy (dy 2026-12-31 04:52: "너무 억지 개그야 … 그냥
    /// 블라블라 하는 음성을 기도 음성이 그런 느낌으로 가도록"): the old priest's "블라블라블라…" that the confession book had for a night, now
    /// said as a prayer. No real prayer. And not a sutra (dy 2026-12-31 06:17: "성악이나 좀 성스러운 음악이 살짝은 들려야 … 너무 불경 같아.
    /// 목소리도 너무 저음"): said on one high note as a priest at mass does, a choir and an organ far behind it, very soft.
    /// </summary>
    public sealed partial class PawnRushSkillFx
    {
        /// <summary>Made for both ears (PrHall).</summary>
        static bool PrWide(PrSnd id) => id == PrSnd.Prayer || id == PrSnd.Amen || id == PrSnd.Grace;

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

        // ---------------------------------------------------------------- the old priest

        static readonly Vowel OldEu = new Vowel(340f, 1250f, 2250f), OldEl = new Vowel(330f, 980f, 2500f), OldLa = new Vowel(700f, 1120f, 2450f), OldHum = new Vowel(260f, 900f, 2100f);
        const float OldTone = 55f, OldDown = -2f;   // the note he prays on, and how far all of it is moved (the f below middle c: 175 Hz)

        /// <summary>An old throat is never quite still.</summary>
        static float PrOld(float t) => 1f + 0.013f * PSin(PrTau * 4.6f * t) + 0.009f * PSin(PrTau * 27f * t);

        /// <summary>Where each phrase (PrayerAct.Phrases) goes on its last word but one, and on its last: as a priest at mass lets his one
        /// note sink or rise at a full stop. The last of all comes home step by step.</summary>
        static readonly float[][] prClose =
        {
            new[] { 57f, 55f }, new[] { 53f, 55f }, new[] { 53f, 52f }, new[] { 55f, 53f }, new[] { 57f, 55f }, new[] { 53f, 52f }, new[] { 53f, 55f }, new[] { 53f, 52f, 50f, 48f },
        };

        /// <summary>The choir far behind him: a chord from this second on (bass, tenor, alto, soprano). His note belongs to nearly all of
        /// them; they change where he draws breath.</summary>
        static readonly (float at, float[] four)[] prChoirWay =
        {
            (0f, new[] { 48f, 55f, 64f, 72f }), (2.95f, new[] { 47f, 55f, 62f, 71f }), (5.3f, new[] { 45f, 57f, 64f, 72f }), (8.6f, new[] { 41f, 57f, 65f, 72f }),
            (11.2f, new[] { 40f, 55f, 64f, 72f }), (13.4f, new[] { 43f, 55f, 62f, 71f }), (15.2f, new[] { 48f, 55f, 64f, 76f }), (18.45f, new[] { 41f, 57f, 65f, 74f }),
            (20.5f, new[] { 43f, 55f, 62f, 74f }), (21.85f, new[] { 48f, 55f, 64f, 72f }),
        };

        /// <summary>A choir and an organ behind a priest, both sides, in their own great echo; how strong by time.</summary>
        static float[] PrBehind((float at, float[] four)[] way, float seconds, float ring, Vowel low, Vowel high, Func<float, float> level)
        {
            var l = new float[(int)(seconds * PrRate)];
            var r = new float[l.Length];
            float[] loud = { 0.45f, 0.45f, 0.65f, 0.9f }, where = { 0.15f, -0.4f, 0.45f, -0.15f }, size = { 0.94f, 1f, 1.1f, 1.16f };
            for (int part = 0; part < 4; part++)
                for (int one = -1; one < 2; one++)
                {
                    var line = new PrTone[way.Length];
                    for (int i = 0; i < way.Length; i++)
                    {
                        float till = i + 1 < way.Length ? way[i + 1].at : seconds;
                        line[i] = new PrTone(way[i].at, till - way[i].at, way[i].four[part] + OldDown, part < 2 ? low : high);
                    }
                    PrSingLine(l, r, line, size[part], loud[part], where[part] + 0.3f * one, 700 + part * 10 + one, 1.05f, false, 0.22f);
                }
            for (int i = 0; i < way.Length; i++)
            {
                float till = i + 1 < way.Length ? way[i + 1].at : seconds;
                PrPipe(l, r, way[i].at, till - way[i].at, PrHz(way[i].four[0] + OldDown), 0.3f);
                PrPipe(l, r, way[i].at, till - way[i].at, PrHz(way[i].four[0] + OldDown + 12f), 0.12f);
                PrPipe(l, r, way[i].at, till - way[i].at, PrHz(way[i].four[2] + OldDown), 0.05f);
            }
            for (int i = 0; i < l.Length; i++) { float k = level(i / (float)PrRate); l[i] *= k; r[i] *= k; }
            return PrHall(l, r, 0.6f, 1.3f, ring, false);
        }

        /// <summary>The priest with the choir behind him, <paramref name="under"/> decibels below his voice (while he speaks).</summary>
        static float[] PrOver(float[] voice, float[] behind, float under)
        {
            float Loud(float[] d)
            {
                // (Only where there is something: his pauses do not count.)
                double sum = 0;
                int n = 0, step = PrRate / 5;
                for (int i = 0; i + step < d.Length; i += step)
                {
                    double e = 0;
                    for (int k = 0; k < step; k++) e += d[i + k] * d[i + k];
                    e /= step;
                    if (e < 1e-3) continue;
                    sum += e;
                    n++;
                }
                return (float)Math.Sqrt(sum / Math.Max(1, n));
            }
            float k0 = Loud(voice) / Math.Max(1e-5f, Loud(behind)) * (float)Math.Pow(10.0, -under / 20.0);
            var o = new float[voice.Length];
            for (int i = 0; i < o.Length; i++) o[i] = voice[i] + (i < behind.Length ? behind[i] * k0 : 0f);
            float m = 1e-5f;
            foreach (float v in o) m = Math.Max(m, Math.Abs(v));
            for (int i = 0; i < o.Length; i++) o[i] *= 0.92f / m;
            return o;
        }

        /// <summary>Said ten thousand times: "블라 블라 블라 블라~", all on one high note, a word leaned on here and there, each phrase
        /// (PrayerAct.Phrases) closing as a prayer at mass does; a breath; the next. Deadly serious, a choir far behind, in the echo of a
        /// great church.</summary>
        static float[] PrMurmur()
        {
            const float Long = PrayerAct.Three;
            int all = 0, n = 0;
            foreach (var p in PrayerAct.Phrases) all += p.words;
            var from = new float[all];
            var till = new float[all];
            var place = new int[all];   // (0: the first of its phrase; -1: the last; -2: the last but one)
            var phrase = new int[all];
            for (int i = 0; i < PrayerAct.Phrases.Length; i++)
                for (int k = 0; k < PrayerAct.Phrases[i].words; k++, n++)
                {
                    bool end = k == PrayerAct.Phrases[i].words - 1;
                    from[n] = PrayerAct.Phrases[i].at + k * PrayerAct.Phrases[i].each;
                    till[n] = end ? PrayerAct.EndAt(i) : from[n] + PrayerAct.Phrases[i].each;
                    place[n] = end ? -1 : k == PrayerAct.Phrases[i].words - 2 ? -2 : k;
                    phrase[n] = i;
                }
            int Word(float t) { int i = -1; while (i + 1 < all && t >= from[i + 1]) i++; return i; }
            // (More weight with every step: a shade louder.)
            float Weight(int i) => phrase[i] < 2 ? 0f : phrase[i] < 5 ? 0.5f : 1f;
            // His note for word i, x seconds into it.
            float Key(int i, float x)
            {
                var close = prClose[phrase[i]];
                if (place[i] == -2) return close[0];
                if (place[i] == -1)
                {
                    int k = 1;
                    while (k + 1 < close.Length && x > 0.42f + 0.24f * (k - 1)) k++;
                    return close[k];
                }
                return place[i] == 0 ? OldTone - 3f : place[i] % 3 == 2 ? OldTone + 2f : OldTone;
            }
            float key = OldTone;
            float Note(float t)
            {
                // (From note to note in a short slide; asked in the order of time.)
                int i = Word(t);
                float want = i < 0 ? OldTone - 3f : Key(i, t - from[i]);
                key += (want - key) * 0.11f;
                // (A voice dips where the lips close on it: spoken, not played.)
                float dip = i < 0 ? 0f : 0.9f * PExp(-Sq((t - from[i] - 0.02f) / 0.045f));
                return PrHz(key + OldDown - dip) * PrOld(t);
            }
            Vowel Mouth(float t)
            {
                int i = Word(t);
                if (i < 0) return OldHum;
                float x = t - from[i];
                var v = x < 0.045f ? OldHum : x < 0.1f ? PrMix(OldHum, OldEu, (x - 0.045f) / 0.03f) : x < 0.16f ? PrMix(OldEu, OldEl, (x - 0.1f) / 0.03f) : PrMix(OldEl, OldLa, (x - 0.16f) / 0.05f);
                return place[i] == -1 ? PrMix(v, OldHum, (x - (till[i] - from[i]) + 0.3f) / 0.28f) : v;   // (the last one closes in a hum)
            }
            float Level(float t)
            {
                int i = Word(t);
                if (i < 0) return 0f;
                float x = t - from[i], left = till[i] - t;
                float syllable = x < 0.045f ? 0.12f : x < 0.1f ? 0.62f * P01((x - 0.045f) * 60f) : x < 0.16f ? 0.45f : P01(0.45f + (x - 0.16f) * 12f);
                return syllable * P01(left * (place[i] == -1 ? 3.2f : 14f)) * (place[i] == -1 ? 0.95f : place[i] % 3 == 2 ? 1f : 0.86f) * (0.82f + 0.18f * Weight(i));
            }
            var d = new float[(int)(Long * PrRate)];
            PrVoice(d, Note, Mouth, Level, 1.13f);
            PrLevel(d, 1f);
            // The air in it, and the breath he draws between two phrases.
            var air = PrBand(Long, 131, t => 1500f, 0.8f, t =>
            {
                float s = 0.2f * Level(t);
                for (int i = 0; i < PrayerAct.Phrases.Length; i++)
                {
                    float x = PrayerAct.Phrases[i].at - 0.05f - t;
                    if (x > 0f && x < 0.34f) s += 0.085f * P01(x * 14f) * P01((0.34f - x) * 5f);
                }
                return s;
            });
            for (int i = 0; i < d.Length && i < air.Length; i++) d[i] += air[i];
            PrDull(d, 0.62f, 0.8f);
            // (The choir a little nearer with every step.)
            var behind = PrBehind(prChoirWay, Long, 4.2f, VowO, VowA, t => P01(t / 1.6f) * (0.72f + 0.12f * P01((t - PrayerAct.One) / 2f) + 0.16f * P01((t - PrayerAct.Two) / 2f)));
            return PrOver(PrHall(d, (float[])d.Clone(), 0.8f, 1f, 2.8f, false), behind, 9f);
        }

        /// <summary>"아~멘.": the same voice, a step down as it is sung at mass, the choir with it, and the church rings on after them.</summary>
        static float[] PrAmen()
        {
            const float Long = 4.8f;
            var d = new float[(int)(Long * PrRate)];
            Vowel a = new Vowel(760f, 1220f, 2550f), e = new Vowel(500f, 1750f, 2500f), n = new Vowel(270f, 1450f, 2300f);
            const float M = 0.68f, E = 0.84f, N = 1.5f, End = 2.2f;
            float key = OldTone + 1.4f;
            PrVoice(d, t => { key += ((t < M ? OldTone + 2f : OldTone) - key) * 0.09f; return PrHz(key + OldDown) * PrOld(t); },
                t => t < M ? PrMix(a, OldHum, (t - M + 0.05f) / 0.05f) : t < E ? OldHum : t < N ? PrMix(OldHum, e, (t - E) / 0.06f) : PrMix(e, n, (t - N) / 0.09f),
                t => t < M ? P01(t * 9f) : t < E ? 0.5f : t < N ? P01(0.5f + (t - E) * 9f) : (0.5f + 0.5f * P01((N + 0.1f - t) * 10f)) * P01((End - t) * 1.9f), 1.13f);
            PrLevel(d, 1f);
            var air = PrBand(End, 133, t => 1500f, 0.8f, t => 0.16f * P01(t * 9f) * P01((End - t) * 2f));
            for (int i = 0; i < air.Length; i++) d[i] += air[i];
            PrDull(d, 0.62f, 0.8f);
            var behind = PrBehind(new[] { (0f, new[] { 41f, 57f, 65f, 72f }), (M, new[] { 48f, 55f, 64f, 72f }) }, Long, 4.2f, VowO, VowA, t => P01(t / 0.2f) * P01((3.1f - t) / 1.1f));
            return PrOver(PrHall(d, (float[])d.Clone(), 0.8f, 1.6f, 3.8f, false), behind, 8f);
        }

        /// <summary>Takes the edge off a voice (the smaller the two, the duller).</summary>
        static void PrDull(float[] d, float a, float b)
        {
            float low = 0f, lower = 0f;
            for (int i = 0; i < d.Length; i++) { low += (d[i] - low) * a; lower += (low - lower) * b; d[i] = lower; }
        }
    }
}
