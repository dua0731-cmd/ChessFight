using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ChessFight.Game;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1251: the sounds of the bishop's prayer, all made in code: bells, a choir, a praying priest and a barking sermon out of sung vowels (a buzz
    /// shaped by a mouth's resonances), doves, bonks. Computed on another thread when a course has a bishop who prays; one not
    /// ready yet stays silent.
    /// </summary>
    public sealed partial class PawnRushSkillFx
    {
        enum PrSnd
        {
            Bell, Chant, Chime, Fanfare, Pop, Fail, Swish, Bonk, Snap, Coo, Flap, Peck, Tick, Coin, Rise, Thud, Choir, Woof, Slap, Sob,
            Sneeze, Scream, Suck, Slip, Door, Organ, Sheep, Chain, Boom, Lock, Snore,
            // The prayer itself (PawnRushSkillFx.PrayerHymn.cs): the mat, all he says, the end.
            Cloth, Prayer, Amen,
            // 제네시스 and 딸랑이 종 (PawnRushSkillFx.PrayerMore.cs).
            Beam, Grace, Ting,
        }

        const int PrRate = 22050;
        static readonly AudioClip[] prClips = new AudioClip[Enum.GetValues(typeof(PrSnd)).Length];
        static readonly Task<float[]>[] prMaking = new Task<float[]>[prClips.Length];

        static void PrSoundsWarm()
        {
            if (prMaking[0] != null) return;
            // One after the other on one thread: the match keeps the rest of the machine. What is heard first is made first: the prayer.
            Task before = Task.CompletedTask;
            for (int j = 0; j < prMaking.Length; j++)
            {
                int i = (j + (int)PrSnd.Cloth) % prMaking.Length;
                var id = (PrSnd)i;
                var t = before.ContinueWith(_ => PrMake(id), TaskScheduler.Default);
                prMaking[i] = t;
                before = t;
            }
        }

        static AudioClip PrClip(PrSnd id)
        {
            int i = (int)id;
            if (prClips[i] != null) return prClips[i];
            PrSoundsWarm();
            if (!prMaking[i].IsCompleted || prMaking[i].IsFaulted) return null;
            var data = prMaking[i].Result;
            int wide = PrWide(id) ? 2 : 1;
            var clip = AudioClip.Create("Prayer " + id, data.Length / wide, wide, PrRate, false);
            clip.SetData(data, 0);
            clip.hideFlags = HideFlags.HideAndDontSave;
            return prClips[i] = clip;
        }

        /// <summary>Heard fainter with the distance, silent past <paramref name="reach"/> metres.</summary>
        void PrSound(PrSnd id, Vector3 at, float level, float pitch = 1f, float reach = 35f, float delay = 0f)
        {
            if (hush) return;
            float near = PrNear(at, reach);
            if (near <= 0.01f) return;
            var clip = PrClip(id);
            if (clip == null) return;
            UltAudioBuild();
            UltPlay(clip, level * Mathf.Pow(near, 0.8f), delay, pitch);
        }

        /// <summary>A sound that goes on (a choir): its owner sets the volume each frame and destroys it.</summary>
        AudioSource PrLoop(PrSnd id, float pitch = 1f)
        {
            var clip = PrClip(id);
            if (clip == null || SwordLook) return null;
            var src = root.gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.loop = true;
            src.clip = clip;
            src.pitch = pitch;
            src.volume = 0f;
            src.Play();
            return src;
        }

        static float PrVolume(float level) => Mathf.Clamp01(level * GameSettings.Effects);

        // ---------------------------------------------------------------- making them

        const float PrTau = Mathf.PI * 2f;
        static float PSin(float x) => (float)Math.Sin(x);
        static float PExp(float x) => (float)Math.Exp(x);
        static float P01(float x) => x < 0f ? 0f : x > 1f ? 1f : x;

        static float[] PrFill(float seconds, Func<float, float> f)
        {
            var d = new float[(int)(seconds * PrRate)];
            for (int i = 0; i < d.Length; i++) d[i] = f(i / (float)PrRate);
            return d;
        }

        static float[] PrLevel(float[] d, float peak = 0.9f, bool ends = true)
        {
            float m = 1e-5f;
            foreach (float x in d) m = Math.Max(m, Math.Abs(x));
            float k = peak / m;
            int n = Math.Min(d.Length / 4, PrRate / 120);
            for (int i = 0; i < d.Length; i++)
            {
                d[i] *= k;
                if (!ends) continue;
                if (i < n / 4) d[i] *= i * 4f / n;
                int back = d.Length - 1 - i;
                if (back < n) d[i] *= back / (float)n;
            }
            return d;
        }

        static float[] PrNoise(int n, int seed)
        {
            var r = new System.Random(seed);
            var d = new float[n];
            for (int i = 0; i < n; i++) d[i] = (float)(r.NextDouble() * 2 - 1);
            return d;
        }

        /// <summary>Noise through a band (centre and width by time).</summary>
        static float[] PrBand(float seconds, int seed, Func<float, float> centre, float q, Func<float, float> level)
        {
            int n = (int)(seconds * PrRate);
            var x = PrNoise(n, seed);
            float lo = 0f, band = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)PrRate, f = 2f * PSin(Mathf.PI * Math.Min(centre(t), PrRate * 0.22f) / PrRate);
                float hi = x[i] - lo - band / q;
                band += f * hi;
                lo += f * band;
                x[i] = band * level(t);
            }
            return x;
        }

        struct Vowel { public float a, b, c; public Vowel(float a, float b, float c) { this.a = a; this.b = b; this.c = c; } }
        static readonly Vowel VowA = new Vowel(800f, 1200f, 2700f), VowO = new Vowel(480f, 820f, 2600f), VowU = new Vowel(330f, 700f, 2300f),
            VowI = new Vowel(300f, 2250f, 3000f), VowE = new Vowel(520f, 1850f, 2550f), VowM = new Vowel(250f, 1000f, 2200f);

        /// <summary>A sung or spoken voice: harmonics of a buzz, each as loud as the mouth lets it be; the vowel, the note and
        /// the loudness by time.</summary>
        static void PrVoice(float[] to, Func<float, float> note, Func<float, Vowel> mouth, Func<float, float> level, float size = 1f, float phase = 0f, float from = 0f)
        {
            const int Block = 64;
            double ph = phase;
            float lastF = note(0f);
            const int H = 34;
            var amp = new float[H + 1];
            var was = new float[H + 1];
            int start = (int)(from * PrRate);
            for (int i = 0; i + start < to.Length; i += Block)
            {
                float t = i / (float)PrRate, f = note(t), l = level(t);
                var v = mouth(t);
                for (int h = 1; h <= H; h++)
                {
                    float x = f * h;
                    if (x > PrRate * 0.45f) { amp[h] = 0f; continue; }
                    float A(float centre, float wide) { float d = (x - centre * size) / wide; return 1f / (1f + d * d); }
                    amp[h] = l * (A(v.a, 90f) + 0.55f * A(v.b, 110f) + 0.22f * A(v.c, 170f) + 0.02f) / (1f + 0.25f * h);
                }
                for (int k = 0; k < Block && i + k + start < to.Length; k++)
                {
                    float u = k / (float)Block;
                    ph += (lastF + (f - lastF) * u) / PrRate;
                    float s = 0f;
                    for (int h = 1; h <= H; h++)
                    {
                        float a = was[h] + (amp[h] - was[h]) * u;
                        if (a > 1e-4f) s += a * (float)Math.Sin(PrTau * ((ph * h) % 1.0));
                    }
                    to[i + k + start] += s;
                }
                lastF = f;
                Array.Copy(amp, was, amp.Length);
            }
        }

        static Vowel PrMix(Vowel x, Vowel y, float k) { k = P01(k); return new Vowel(x.a + (y.a - x.a) * k, x.b + (y.b - x.b) * k, x.c + (y.c - x.c) * k); }

        static float PrPing(float f, float t, float fade) => t < 0f ? 0f : (PSin(PrTau * f * t) + 0.4f * PSin(PrTau * f * 2.76f * t) * PExp(-t * fade) + 0.2f * PSin(PrTau * f * 5.4f * t) * PExp(-t * fade * 2f)) * PExp(-t * fade) * P01(t * 400f);

        static float[] PrMake(PrSnd id)
        {
            switch (id)
            {
                case PrSnd.Cloth: return PrMatFlap();
                case PrSnd.Prayer: return PrMurmur();
                case PrSnd.Amen: return PrAmen();
                case PrSnd.Beam: return PrBeam();
                case PrSnd.Grace: return PrGrace();
                case PrSnd.Ting: return PrTing();
                case PrSnd.Bell:
                {
                    // A cathedral's bell: hum, prime, a minor third, fifth, nominal and up, each dying at its own rate, the strike's clang.
                    float[] ratio = { 0.5f, 1f, 1.19f, 1.5f, 2f, 2.51f, 2.66f, 3.01f, 4.07f, 5.2f, 6.4f };
                    float[] loud = { 0.6f, 0.75f, 0.7f, 0.4f, 1f, 0.5f, 0.45f, 0.4f, 0.32f, 0.2f, 0.14f };
                    float[] fade = { 0.7f, 1f, 1.2f, 1.6f, 1.7f, 2.6f, 2.8f, 3.2f, 4.4f, 6f, 8f };
                    const float F0 = 155f;
                    return PrLevel(PrFill(3.6f, t =>
                    {
                        float s = 0f;
                        for (int i = 0; i < ratio.Length; i++)
                            s += loud[i] * PExp(-t * fade[i]) * (PSin(PrTau * F0 * ratio[i] * t) + 0.5f * PSin(PrTau * F0 * ratio[i] * 1.004f * t));
                        return s * P01(t * 900f) + 0.5f * PSin(PrTau * 1730f * t) * PExp(-t * 45f);
                    }));
                }
                case PrSnd.Chant:
                {
                    // Mumbled Latin that is no word at all: a low voice over changing vowels.
                    Vowel[] say = { VowO, VowM, VowE, VowU, VowM, VowA, VowU, VowM };
                    var d = new float[(int)(1.42f * PrRate)];
                    PrVoice(d, t => 98f * (1f + 0.006f * PSin(PrTau * 5.2f * t)) * (t > 1.05f ? 0.89f : 1f), t =>
                    {
                        float x = t / 0.175f;
                        int i = Math.Min(say.Length - 1, (int)x);
                        return PrMix(say[i], say[Math.Min(say.Length - 1, i + 1)], (x - i - 0.6f) / 0.4f);
                    }, t => (0.62f + 0.38f * Math.Abs(PSin(Mathf.PI * t / 0.175f))) * P01(t * 14f) * P01((1.42f - t) * 9f));
                    return PrLevel(d, 0.75f);
                }
                case PrSnd.Chime: return PrLevel(PrFill(1.5f, t => PrPing(1046.5f, t, 3.2f) + 0.8f * PrPing(1318.5f, t - 0.07f, 3.2f) + 0.8f * PrPing(1568f, t - 0.14f, 3f)), 0.7f);
                case PrSnd.Fanfare: return PrLevel(PrFill(1.6f, t => PrPing(784f, t, 5f) + PrPing(1046.5f, t - 0.08f, 5f) + PrPing(1318.5f, t - 0.16f, 5f) + 1.3f * PrPing(1568f, t - 0.24f, 2.6f) + 0.9f * PrPing(2093f, t - 0.32f, 2.6f)), 0.75f);
                case PrSnd.Pop: return PrLevel(PrFill(0.22f, t => PSin(PrTau * (340f * t + 1500f * t * t)) * PExp(-t * 16f)), 0.85f);
                case PrSnd.Fail:
                {
                    var d = new float[(int)(0.95f * PrRate)];
                    PrVoice(d, t => (t < 0.28f ? 311f : t < 0.56f ? 277f : 233f - 60f * (t - 0.56f)) * (1f + 0.02f * PSin(PrTau * 7f * t)), t => PrMix(VowU, VowA, 0.5f + 0.5f * PSin(PrTau * 3.5f * t)), t => P01(t * 40f) * P01((0.95f - t) * 6f));
                    return PrLevel(d, 0.7f);
                }
                case PrSnd.Swish: return PrLevel(PrBand(0.32f, 3, t => 500f + 2600f * PSin(Mathf.PI * P01(t / 0.3f)), 2.2f, t => PSin(Mathf.PI * P01(t / 0.32f))), 0.6f);
                case PrSnd.Bonk:
                {
                    // An empty head: a wood block with a hollow answer.
                    var click = PrNoise((int)(0.5f * PrRate), 5);
                    return PrLevel(PrFill(0.5f, t =>
                        1f * PSin(PrTau * (720f * t - 260f * t * t)) * PExp(-t * 24f) + 0.7f * PSin(PrTau * 1165f * t) * PExp(-t * 42f) + 0.55f * PSin(PrTau * 236f * t) * PExp(-t * 11f)
                        + 0.6f * click[Math.Min(click.Length - 1, (int)(t * PrRate))] * PExp(-t * 160f)), 0.95f);
                }
                case PrSnd.Snap:
                {
                    var n = PrNoise((int)(0.6f * PrRate), 9);
                    return PrLevel(PrFill(0.6f, t =>
                    {
                        float x = n[Math.Min(n.Length - 1, (int)(t * PrRate))];
                        float g = PExp(-t * 60f) + (t > 0.06f ? 0.8f * PExp(-(t - 0.06f) * 70f) : 0f) + (t > 0.13f ? 0.5f * PExp(-(t - 0.13f) * 60f) : 0f);
                        return x * g + 0.6f * PSin(PrTau * 410f * t) * PExp(-t * 26f) + 0.4f * PSin(PrTau * 150f * t) * PExp(-t * 12f);
                    }));
                }
                case PrSnd.Coo:
                {
                    // "Gu-gu-guu": a throat closed, the note bending up and down.
                    var d = new float[(int)(0.85f * PrRate)];
                    PrVoice(d, t => 400f + 70f * PSin(Mathf.PI * (t < 0.2f ? t / 0.2f : t < 0.4f ? (t - 0.2f) / 0.2f : (t - 0.4f) / 0.45f)) + 14f * PSin(PrTau * 23f * t), t => VowU,
                        t => (t < 0.18f ? PSin(Mathf.PI * t / 0.18f) : t < 0.22f ? 0f : t < 0.38f ? PSin(Mathf.PI * (t - 0.22f) / 0.16f) : t < 0.42f ? 0f : PSin(Mathf.PI * P01((t - 0.42f) / 0.43f))) * (0.75f + 0.25f * PSin(PrTau * 23f * t)));
                    return PrLevel(d, 0.65f);
                }
                case PrSnd.Flap:
                {
                    var n = PrBand(0.7f, 21, t => 900f, 0.8f, t => 1f);
                    return PrLevel(PrFill(0.7f, t =>
                    {
                        float beat = t * 13f, x = beat - (int)beat;
                        return n[Math.Min(n.Length - 1, (int)(t * PrRate))] * PExp(-x * 7f) * P01(x * 14f) * P01((0.7f - t) * 5f);
                    }), 0.6f);
                }
                case PrSnd.Peck: return PrLevel(PrFill(0.09f, t => PSin(PrTau * 1900f * t) * PExp(-t * 75f) + 0.6f * PSin(PrTau * 820f * t) * PExp(-t * 55f)), 0.55f);
                case PrSnd.Tick: return PrLevel(PrFill(0.14f, t => PSin(PrTau * 2350f * t) * PExp(-t * 65f) + 0.7f * PSin(PrTau * 1180f * t) * PExp(-t * 45f)), 0.6f);
                case PrSnd.Coin: return PrLevel(PrFill(0.55f, t =>
                {
                    float s = 0f;
                    float[] at = { 0f, 0.06f, 0.1f, 0.17f, 0.22f, 0.3f }, f = { 3180f, 2740f, 3520f, 2960f, 3900f, 3300f };
                    for (int i = 0; i < at.Length; i++) s += PrPing(f[i], t - at[i], 18f) * (1f - 0.1f * i);
                    return s;
                }), 0.55f);
                case PrSnd.Rise: return PrLevel(PrFill(1.5f, t =>
                {
                    float s = 0f;
                    for (int i = 0; i < 9; i++) s += PrPing(523.25f * (float)Math.Pow(2.0, new[] { 0, 2, 4, 7, 9, 12, 14, 16, 19 }[i] / 12.0), t - i * 0.1f, 5f) * 0.6f;
                    return s + 0.25f * PSin(PrTau * (220f * t + 260f * t * t)) * P01(t * 3f) * P01((1.5f - t) * 4f);
                }), 0.7f);
                case PrSnd.Thud:
                {
                    var n = PrNoise((int)(0.6f * PrRate), 13);
                    return PrLevel(PrFill(0.6f, t => PSin(PrTau * (92f * t - 50f * t * t)) * PExp(-t * 8f) + 0.4f * n[Math.Min(n.Length - 1, (int)(t * PrRate))] * PExp(-t * 45f)), 0.95f);
                }
                case PrSnd.Choir:
                {
                    // Four voices, "a" and "o" in turns over two chords; four seconds that join end to end.
                    const float Long = 4f;
                    var d = new float[(int)(Long * PrRate)];
                    float[][] chord = { new[] { 392f, 523.25f, 659.25f, 783.99f }, new[] { 349.23f, 523.25f, 698.46f, 880f } };
                    for (int v = 0; v < 4; v++)
                        for (int k = 0; k < 2; k++)
                        {
                            int vv = v;
                            float det = 1f + (k == 0 ? -0.0025f : 0.003f) * (1f + v * 0.3f), rate = 5.1f + 0.35f * v + 0.2f * k;
                            // Whole turns of the note in the loop, or its seam clicks.
                            PrVoice(d, t => (t < 2f ? chord[0][vv] : chord[1][vv]) * det * (1f + 0.007f * PSin(PrTau * rate * t)), t => PrMix(VowA, VowO, t < 2f ? t - 0.9f : 3.6f - t),
                                t => (0.75f + 0.25f * PSin(Mathf.PI * (t % 2f) / 2f)) * P01((t % 2f) * 9f + 0.02f) * P01((2f - t % 2f) * 9f + 0.02f), 1.12f, v * 0.21f + k * 0.4f);
                        }
                    return PrLevel(d, 0.6f, false);
                }
                case PrSnd.Woof:
                {
                    // "Wal!": from u to a, shut by an l, hoarse.
                    var d = new float[(int)(0.17f * PrRate)];
                    PrVoice(d, t => 205f + 120f * PSin(Mathf.PI * P01(t / 0.13f)) + 12f * PSin(PrTau * 61f * t), t => t < 0.09f ? PrMix(VowU, VowA, t / 0.045f) : PrMix(VowA, VowI, (t - 0.09f) / 0.12f), t => P01(t * 90f) * P01((0.17f - t) * 26f));
                    var n = PrBand(0.17f, 31, t => 1500f, 1.2f, t => 0.16f * P01(t * 90f) * PExp(-t * 16f));
                    PrLevel(d, 1f);
                    for (int i = 0; i < d.Length && i < n.Length; i++) d[i] += n[i];
                    return PrLevel(d, 0.85f);
                }
                case PrSnd.Slap:
                {
                    var n = PrBand(0.3f, 41, t => 2100f - 3500f * t, 0.9f, t => PExp(-t * 32f));
                    return PrLevel(PrFill(0.3f, t => n[Math.Min(n.Length - 1, (int)(t * PrRate))] * 1.2f + 0.7f * PSin(PrTau * 165f * t) * PExp(-t * 24f)), 0.95f);
                }
                case PrSnd.Sob:
                {
                    var d = new float[(int)(0.8f * PrRate)];
                    PrVoice(d, t => 520f - 130f * ((t % 0.4f) / 0.4f) + 18f * PSin(PrTau * 9f * t), t => PrMix(VowU, VowE, (t % 0.4f) / 0.2f), t => PSin(Mathf.PI * P01((t % 0.4f) / 0.3f)) * (t < 0.4f ? 1f : 0.75f));
                    return PrLevel(d, 0.55f);
                }
                case PrSnd.Sneeze:
                {
                    // "E...tchu!"
                    var d = new float[(int)(0.75f * PrRate)];
                    PrVoice(d, t => t < 0.25f ? 300f + 260f * t / 0.25f : 430f - 260f * (t - 0.3f), t => t < 0.28f ? VowE : PrMix(VowI, VowU, (t - 0.32f) / 0.2f), t => t < 0.25f ? 0.5f * P01(t * 20f) * P01((0.25f - t) * 30f) : t < 0.33f ? 0f : PExp(-(t - 0.33f) * 9f));
                    PrLevel(d, 0.8f);
                    var n = PrBand(0.75f, 51, t => 3600f - 1800f * t, 0.8f, t => t < 0.29f ? 0f : PExp(-(t - 0.29f) * 11f) * 1.4f);
                    for (int i = 0; i < d.Length; i++) d[i] += n[i];
                    return PrLevel(d, 0.9f);
                }
                case PrSnd.Scream:
                {
                    var d = new float[(int)(1.3f * PrRate)];
                    PrVoice(d, t => 760f - 330f * t + 26f * PSin(PrTau * 8f * t), t => PrMix(VowA, VowO, t - 0.3f), t => P01(t * 25f) * P01((1.3f - t) * 2.4f));
                    return PrLevel(d, 0.7f);
                }
                case PrSnd.Suck: return PrLevel(PrBand(0.6f, 61, t => 300f + 4200f * t * t * 2.7f, 3f, t => P01(t * 5f) * P01((0.6f - t) * 25f)), 0.7f);
                case PrSnd.Slip: return PrLevel(PrFill(0.6f, t => PSin(PrTau * (1500f * t - 950f * t * t)) * P01(t * 40f) * P01((0.6f - t) * 6f) + 0.3f * PSin(PrTau * (3000f * t - 1900f * t * t)) * P01((0.6f - t) * 6f)), 0.5f);
                case PrSnd.Door:
                {
                    var n = PrBand(1.2f, 71, t => 420f + 260f * PSin(PrTau * 2.2f * t), 9f, t => 0.7f * P01(t * 9f) * P01((0.95f - t) * 6f));
                    return PrLevel(PrFill(1.2f, t => n[Math.Min(n.Length - 1, (int)(t * PrRate))] * 1.6f + (t > 0.9f ? PSin(PrTau * 70f * (t - 0.9f)) * PExp(-(t - 0.9f) * 14f) : 0f)), 0.8f);
                }
                case PrSnd.Organ: return PrLevel(PrFill(1.1f, t =>
                {
                    float s = 0f;
                    float[] stop = { 0.5f, 1f, 2f, 3f, 4f, 6f, 8f }, l = { 0.8f, 1f, 0.7f, 0.4f, 0.45f, 0.2f, 0.18f };
                    for (int i = 0; i < stop.Length; i++) s += l[i] * PSin(PrTau * 261.63f * stop[i] * t + i);
                    return s * P01(t * 45f) * P01((1.1f - t) * 5f) * (1f + 0.05f * PSin(PrTau * 6f * t));
                }), 0.7f);
                case PrSnd.Sheep:
                {
                    var d = new float[(int)(0.8f * PrRate)];
                    PrVoice(d, t => 420f - 60f * t + 42f * PSin(PrTau * 11.5f * t), t => t < 0.08f ? PrMix(VowM, VowE, t / 0.08f) : VowE, t => P01(t * 14f) * P01((0.8f - t) * 6f) * (0.7f + 0.3f * PSin(PrTau * 11.5f * t)));
                    return PrLevel(d, 0.65f);
                }
                case PrSnd.Chain: return PrLevel(PrFill(0.7f, t =>
                {
                    float s = 0f;
                    for (int i = 0; i < 9; i++) s += PrPing(1500f + 330f * ((i * 7) % 5), t - i * 0.055f - 0.013f * (i % 3), 30f);
                    return s;
                }), 0.55f);
                case PrSnd.Boom:
                {
                    var n = PrBand(1.1f, 81, t => 700f * PExp(-t * 3f) + 120f, 0.7f, t => PExp(-t * 5f));
                    return PrLevel(PrFill(1.1f, t => 1.4f * n[Math.Min(n.Length - 1, (int)(t * PrRate))] + PSin(PrTau * (70f * t - 18f * t * t)) * PExp(-t * 4f)), 0.95f);
                }
                case PrSnd.Lock: return PrLevel(PrFill(0.4f, t => PrPing(620f, t, 40f) + 0.9f * PrPing(480f, t - 0.13f, 26f) + 0.5f * PSin(PrTau * 120f * t) * (t > 0.13f ? PExp(-(t - 0.13f) * 22f) : 0f)), 0.8f);
                default:
                {
                    var d = new float[(int)(1f * PrRate)];
                    PrVoice(d, t => 70f + 20f * t, t => VowU, t => PSin(Mathf.PI * P01(t)));
                    return PrLevel(d, 0.5f);
                }
            }
        }
    }
}
