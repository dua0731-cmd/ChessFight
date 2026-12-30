using System;
using System.Collections.Generic;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1251: the bishop's own voice at his prayer (dy 2026-12-30 22:08: "노래다. 좀 안 웃기고 너무 과한 것 같아 … 사운드도 웃기게"), spoken by a
    /// mouth made in code: a buzzing throat, five resonances and a nose, hisses and closings between the vowels. One take of the
    /// whole prayer (PrayerAct's clock): "웅얼웅얼", a snore, "커헉!", an innocent "음~?"; "주세요주세요" with his forehead knocking on the mat
    /// ("콩!") and his palms rubbing; a deep breath, then "제발제발제발" up to a squeak with a kettle whistling over it. And apart from it
    /// the solemn "아멘" and the "끄엑!". No real prayer, no music. Numbers only, no Unity: made off the main thread, and it can be
    /// written to a file and measured without the game.
    /// </summary>
    public static class PrayerSpeech
    {
        public const int Rate = 22050;

        const int Hop = 48;   // samples between two shapes of the mouth (2.2 ms)
        const double Tau = Math.PI * 2.0;

        // ---------------------------------------------------------------- the sounds of a word

        /// <summary>One sound: how long (ms), the mouth's three resonances (Hz), how loud the throat, the breath through it, a hiss at the
        /// teeth and where it sits (Hz), how far through the nose.</summary>
        struct Phone
        {
            public float ms, a, b, c, voice, breath, hiss, at, nose;
            public bool firm;   // (does not shrink as much when the word is said fast)
        }

        static Phone Vowel(float ms, float a, float b, float c, float voice = 1f) => new Phone { ms = ms, a = a, b = b, c = c, voice = voice };
        static Phone Hum(float ms, float b, float c, float voice = 0.5f) => new Phone { ms = ms, a = 255f, b = b, c = c, voice = voice, nose = 1f };
        static Phone Shut(float ms, float b, float c, float voice = 0.12f) => new Phone { ms = ms, a = 220f, b = b, c = c, voice = voice, firm = true };
        static Phone Hiss(float ms, float at, float loud, float b, float voice = 0f) => new Phone { ms = ms, a = 330f, b = b, c = 2650f, voice = voice, breath = 0.05f, hiss = loud, at = at, firm = true };

        static readonly Phone[] Ung = { Vowel(74f, 350f, 780f, 2300f, 0.85f), Hum(60f, 1150f, 2350f), Vowel(94f, 610f, 1030f, 2550f), Vowel(62f, 360f, 1230f, 2750f, 0.45f) };
        static readonly Phone[] Jung = { Shut(22f, 1800f, 2650f), Hiss(34f, 4100f, 0.42f, 1500f, 0.25f), Vowel(66f, 350f, 850f, 2300f, 0.85f), Hum(58f, 1050f, 2350f), Vowel(90f, 590f, 1010f, 2550f), Vowel(56f, 370f, 1180f, 2700f, 0.5f) };
        static readonly Phone[] Juseyo =
        {
            Shut(26f, 1850f, 2700f), Hiss(40f, 4200f, 0.6f, 1600f, 0.2f), Vowel(62f, 350f, 1050f, 2350f, 0.85f),
            Hiss(66f, 5700f, 0.62f, 1750f), Vowel(88f, 520f, 1880f, 2550f), Vowel(26f, 300f, 2200f, 2850f, 0.8f), Vowel(112f, 420f, 800f, 2500f),
        };
        static readonly Phone[] Jebal =
        {
            Shut(26f, 1850f, 2700f), Hiss(42f, 4200f, 0.62f, 1800f, 0.2f), Vowel(94f, 520f, 1880f, 2550f),
            Shut(40f, 900f, 2250f, 0.16f), Hiss(9f, 1100f, 0.4f, 980f, 0.5f), Vowel(108f, 810f, 1250f, 2550f), Vowel(56f, 380f, 1200f, 2750f, 0.5f),
        };

        // ---------------------------------------------------------------- the mouth over time

        /// <summary>What throat and mouth do, moment by moment. Words are written into it one after the other; then the shapes flow into
        /// each other, as a tongue cannot jump.</summary>
        sealed class Score
        {
            public readonly int count;
            public readonly float[] hz, a, b, c, voice, breath, hiss, at, nose, rough, dull;
            readonly Random dice;

            public Score(float seconds, int seed)
            {
                count = (int)(seconds * Rate / Hop) + 2;
                hz = New(float.NaN); a = New(float.NaN); b = New(float.NaN); c = New(float.NaN); at = New(float.NaN);
                voice = New(0f); breath = New(0f); hiss = New(0f); nose = New(0f); rough = New(0f); dull = New(0f);
                dice = new Random(seed);
            }

            float[] New(float v) { var x = new float[count]; for (int i = 0; i < count; i++) x[i] = v; return x; }
            public float R(float from, float to) => from + (to - from) * (float)dice.NextDouble();
            static int Frame(float t) => (int)Math.Round(t * Rate / Hop);

            /// <summary>A word from <paramref name="t"/> on, <paramref name="seconds"/> long (0: as long as it takes), its tune over its length.</summary>
            public float Say(Phone[] word, float t, float seconds, Func<float, float> tune, float loud, float strain = 0f, float airy = 0.03f)
            {
                float soft = 0f, firm = 0f;
                foreach (var p in word) { if (p.firm) firm += p.ms; else soft += p.ms; }
                float whole = (soft + firm) / 1000f;
                if (seconds <= 0f) seconds = whole;
                // Said fast, the vowels give way first; the closings only half as much.
                float k = seconds / whole, kFirm = k < 1f ? (float)Math.Pow(k, 0.6) : (float)Math.Pow(k, 0.35), kSoft = (seconds * 1000f - firm * kFirm) / soft;
                float s = 0f, off = R(0.975f, 1.025f);
                for (int n = 0; n < word.Length; n++)
                {
                    var p = word[n];
                    float len = p.ms * (p.firm ? kFirm : kSoft) / 1000f;
                    int f0 = Frame(t + s), f1 = Math.Min(count, Frame(t + s + len));
                    for (int f = Math.Max(0, f0); f < f1; f++)
                    {
                        float x = (f * Hop / (float)Rate - t) / seconds;
                        hz[f] = tune(x < 0f ? 0f : x > 1f ? 1f : x);
                        a[f] = p.a * off; b[f] = p.b * off; c[f] = p.c;
                        voice[f] = p.voice * loud;
                        breath[f] = (p.breath + airy * p.voice) * loud;
                        hiss[f] = p.hiss * loud;
                        if (p.hiss > 0f) at[f] = p.at;
                        nose[f] = p.nose;
                        rough[f] = strain;
                    }
                    s += len;
                }
                return t + seconds;
            }

            /// <summary>The shapes run into one another; where nothing is said the mouth stays as it was, or gets ready for what comes.</summary>
            public void Flow()
            {
                foreach (var x in new[] { hz, a, b, c, at }) Fill(x);
                Smooth(hz, 5); Smooth(a, 5); Smooth(b, 6); Smooth(c, 6); Smooth(nose, 4); Smooth(rough, 6);
                Smooth(voice, 3); Smooth(breath, 3); Smooth(hiss, 2);
            }

            void Fill(float[] x)
            {
                int last = -1;
                for (int i = 0; i <= count; i++)
                {
                    if (i < count && float.IsNaN(x[i])) continue;
                    for (int j = last + 1; j < i; j++) x[j] = last < 0 ? i < count ? x[i] : 100f : i >= count ? x[last] : j - last < (i - last) / 2 ? x[last] : x[i];
                    last = i;
                }
            }

            static void Smooth(float[] x, int half)
            {
                for (int go = 0; go < 2; go++)
                {
                    var y = (float[])x.Clone();
                    double sum = 0.0;
                    int n = x.Length;
                    for (int i = -half; i <= half; i++) sum += y[Math.Min(n - 1, Math.Max(0, i))];
                    for (int i = 0; i < n; i++)
                    {
                        x[i] = (float)(sum / (half * 2 + 1));
                        sum += y[Math.Min(n - 1, i + half + 1)] - y[Math.Max(0, i - half)];
                    }
                }
            }
        }

        // ---------------------------------------------------------------- throat, mouth and nose

        /// <summary>One resonance: rings at its pitch, as wide as it is told.</summary>
        struct Ring
        {
            double a, b, c, y1, y2;
            public void Set(double hz, double wide)
            {
                double r = Math.Exp(-Math.PI * wide / Rate);
                c = -r * r;
                b = 2.0 * r * Math.Cos(Tau * Math.Min(hz, Rate * 0.47) / Rate);
                a = 1.0 - b - c;
            }
            public double Go(double x) { double y = a * x + b * y1 + c * y2; y2 = y1; y1 = y; return y; }
            /// <summary>How much it lifts a tone of that pitch.</summary>
            public double Peak(double hz)
            {
                double w = Tau * hz / Rate, re = 1.0 - b * Math.Cos(w) - c * Math.Cos(2.0 * w), im = b * Math.Sin(w) + c * Math.Sin(2.0 * w);
                return Math.Abs(a) / Math.Sqrt(re * re + im * im);
            }
            /// <summary>The same turned round: a hole in the sound at that pitch.</summary>
            public double Hole(double x) { double y = (x - b * y1 - c * y2) / a; y2 = y1; y1 = x; return y; }
        }

        /// <summary>Speaks a score. <paramref name="size"/>: how small the head (1: a man's).</summary>
        static float[] Speak(Score s, float size, float stuffy, int seed)
        {
            s.Flow();
            var d = new float[(s.count - 2) * Hop];
            var dice = new Random(seed);
            Ring r1 = default, r2 = default, r3 = default, r4 = default, r5 = default, np = default, nz = default, h1 = default, h2 = default;
            double turn = 1.0, long1 = 1.0, loud1 = 1.0, tilt = 0.0, low = 0.0, low2 = 0.0, before = 0.0, wander = 0.0, dark = 0.0, dark2 = 0.0;
            bool odd = false;
            for (int i = 0; i < d.Length; i++)
            {
                int f = i / Hop;
                float k = (i - f * Hop) / (float)Hop;
                float M(float[] x) => x[f] + (x[f + 1] - x[f]) * k;
                float voice = M(s.voice), rough = M(s.rough);
                if (i % 8 == 0)
                {
                    float nose = Math.Min(1f, M(s.nose) + stuffy), shut = Math.Max(0f, nose - 0.4f);
                    r1.Set(M(s.a) * size, 70 + 60 * nose);
                    r2.Set(M(s.b) * size, 95 + 220 * shut);
                    r3.Set(M(s.c) * size, 150 + 260 * shut);
                    r4.Set(3500 * size, 260 + 260 * shut);
                    r5.Set(4500 * size, 380);
                    np.Set(270, 110);
                    nz.Set(270 + 260 * nose, 110);
                    double at = M(s.at);
                    h1.Set(at, 900);
                    h2.Set(Math.Min(8800, at * 1.5), 1800);
                }
                // The throat: opens, and snaps shut; no two beats quite alike.
                double noise = dice.NextDouble() * 2.0 - 1.0;
                wander += (noise * 0.02 - wander) * 0.0006;
                turn += M(s.hz) * (1.0 + wander * 14.0) / Rate / long1;
                if (turn >= 1.0)
                {
                    turn -= Math.Floor(turn);
                    odd = !odd;
                    long1 = 1.0 + (dice.NextDouble() - 0.5) * (0.014 + 0.05 * rough) + (odd ? 0.05 * rough : 0.0);
                    loud1 = 1.0 + (dice.NextDouble() - 0.5) * (0.08 + 0.4 * rough) - (odd ? 0.35 * rough : 0.0);
                }
                double open = 0.62 - 0.14 * rough, x = turn / open, g = x < 1.0 ? 2.0 * x - 3.0 * x * x : 0.0;
                double soft = 0.14 + 0.46 * Math.Min(1.0, voice);   // (quiet: dull; loud: bright)
                tilt += (g * loud1 - tilt) * (soft + 0.25 * rough);
                double breath = noise * M(s.breath) * (0.55 + 0.45 * (x < 1.0 ? 1.0 : 0.0));
                double v = tilt * voice + breath * 0.9;
                v = r5.Go(r4.Go(r3.Go(r2.Go(r1.Go(np.Go(nz.Hole(v)))))));
                double hiss = M(s.hiss), hn = noise * hiss;
                v += (h1.Go(hn) * 0.55 + h2.Go(hn) * 0.35) * 0.75;
                // His face in the mat: only what goes through wool.
                double dull = M(s.dull);
                if (dull > 0.001 || dark != 0.0)
                {
                    double q = 0.92 * (1.0 - dull) * (1.0 - dull) + 0.075;
                    dark += (v - dark) * q;
                    dark2 += (dark - dark2) * q;
                    v += (dark2 * (1.0 + 0.5 * dull) - v) * Math.Min(1.0, dull * 1.6);
                }
                // (No rumble, no lasting push.)
                low += (v - low) * 0.012;
                low2 += (low - low2) * 0.012;
                before = v - low2;
                d[i] = (float)before;
            }
            return d;
        }

        // ---------------------------------------------------------------- what is not speech

        static float P01(double v) => v < 0.0 ? 0f : v > 1.0 ? 1f : (float)v;

        /// <summary>Air through a hole that may change: noise round one pitch, <paramref name="wide"/> times that pitch wide, added in.
        /// <paramref name="loud"/>: its level (as strong on the whole as a tone of that size, whatever the pitch and width).</summary>
        static void Blow(float[] d, float from, float seconds, Func<float, float> centre, float wide, Func<float, float> loud, int seed)
        {
            var dice = new Random(seed);
            Ring r = default, q = default;
            double low = 0.0, even = 1.0;
            int s0 = (int)(from * Rate), n = (int)(seconds * Rate);
            for (int i = 0; i < n && s0 + i < d.Length; i++)
            {
                float t = i / (float)Rate;
                if (i % 16 == 0)
                {
                    double hz = centre(t), w = hz * wide;
                    r.Set(hz, w);
                    q.Set(hz * 1.02, w * 1.3);
                    even = 1.2 / (r.Peak(hz) * q.Peak(hz) * Math.Sqrt(Math.Min(1.0, w * 1.1 / (Rate * 0.5))));
                }
                double v = q.Go(r.Go(dice.NextDouble() * 2.0 - 1.0)) * even;
                low += (v - low) * 0.02;
                if (s0 + i >= 0) d[s0 + i] += (float)(v - low) * loud(t);
            }
        }

        /// <summary>"콩": a hollow round head on wool over stone.</summary>
        static void Knock(float[] d, float at, float loud, float pitch)
        {
            int s0 = (int)(at * Rate), n = (int)(0.16f * Rate);
            var dice = new Random(s0);
            double turn = 0.0, turn2 = 0.0, low = 0.0;
            for (int i = 0; i < n && s0 + i < d.Length; i++)
            {
                float t = i / (float)Rate;
                double hz = pitch * (1.0 + 0.55 * Math.Exp(-t * 90.0));
                turn += hz / Rate;
                turn2 += hz * 2.42 / Rate;
                low += (dice.NextDouble() * 2.0 - 1.0 - low) * 0.22;
                d[s0 + i] += loud * (float)(Math.Sin(Tau * turn) * Math.Exp(-t * 34.0) + 0.45 * Math.Sin(Tau * turn2) * Math.Exp(-t * 60.0) + 1.1 * low * Math.Exp(-t * 130.0)) * P01(t * 1500f);
            }
        }

        // ---------------------------------------------------------------- the whole prayer

        /// <summary>His prayer from the first word to the last "제발", PrayerAct.Three seconds long.</summary>
        public static float[] Take()
        {
            var s = new Score(PrayerAct.Three, 11);
            const float Low = 112f;   // (his everyday voice)

            // 1. Mumbling to himself, on one tone, half asleep; and then quite asleep.
            for (int i = 0; i < PrayerAct.Mumbles.Length; i++)
            {
                var (at, fast, note) = PrayerAct.Mumbles[i];
                float f = Low * note, sink = fast < 0.5f ? 0.32f : i == 5 ? 0.12f : 0.05f, loud = fast < 0.5f ? 0.42f : i > 6 ? 0.72f : 0.6f;
                s.Say(i % 3 == 2 ? Jung : Ung, at, 0.285f / fast, x => f * (1f + 0.05f * (float)Math.Sin(x * Math.PI) - sink * x), loud, fast < 0.5f ? 0.35f : 0.1f, 0.05f);
            }
            // Asleep: "드르렁", the palate flapping on the breath he draws.
            s.Say(new[] { Vowel(120f, 480f, 1150f, 2350f, 0.7f), Vowel(420f, 620f, 1300f, 2500f), Vowel(120f, 420f, 1500f, 2500f, 0.5f) }, 2.5f, 0.6f, x => 44f + 26f * x, 0.75f, 0.8f, 0.85f);
            // The snort: "커-헉!"
            s.Say(new[] { Vowel(90f, 640f, 1150f, 2500f), Vowel(110f, 760f, 1250f, 2600f, 0.8f) }, PrayerAct.Snort + 0.09f, 0.2f, x => 210f - 95f * x, 0.75f, 1f, 0.5f);
            // "음~?" to the left, "음~." to the right: nothing has happened.
            s.Say(new[] { Hum(330f, 1000f, 2200f, 0.62f) }, PrayerAct.LookLeft + 0.02f, 0.34f, x => 150f + 62f * x * x + 5f * (float)Math.Sin(x * 30f), 0.72f, 0f, 0.02f);
            s.Say(new[] { Hum(330f, 1000f, 2200f, 0.62f) }, PrayerAct.LookRight + 0.02f, 0.33f, x => 205f - 70f * x + 5f * (float)Math.Sin(x * 30f), 0.72f, 0f, 0.02f);

            // 2. "주세요": two to a bow, whining at first, then ever faster.
            for (int i = 0; i < PrayerAct.BowCount; i++)
            {
                float from = PrayerAct.Bows[i], whole = PrayerAct.Bows[i + 1] - from, late = i / (PrayerAct.BowCount - 1f);
                for (int half = 0; half < 2; half++)
                {
                    float f = (148f + 78f * late) * s.R(0.97f, 1.03f) * (half == 0 ? 1f : 1.06f), whine = 0.3f * (1f - late) + 0.06f;
                    float Tune(float x) => f * (x < 0.42f ? 0.92f + 0.3f * x / 0.42f : 1.22f + whine * 0.4f * (float)Math.Sin((x - 0.42f) / 0.58f * Math.PI) - (0.12f + whine) * (x - 0.42f) / 0.58f);
                    s.Say(Juseyo, from + whole * (half == 0 ? 0f : 0.5f), whole * 0.48f, Tune, 0.8f + 0.2f * late, 0.12f + 0.2f * late, 0.06f);
                }
            }

            // 3. "제발": from a plea to a squeak; his voice cracks now and then.
            for (int i = 0; i < PrayerAct.PleaCount; i++)
            {
                float from = PrayerAct.Pleas[i], whole = PrayerAct.PleaLong[i], late = i / (PrayerAct.PleaCount - 1f);
                float f = (150f + 200f * late * late + 25f * late) * s.R(0.97f, 1.03f), crack = i % 6 == 4 ? 0.55f : 0f;
                float Tune(float x) => f * (0.94f + 0.26f * (float)Math.Sin(Math.Min(1f, x / 0.7f) * Math.PI * 0.62f) - 0.12f * x) * (1f + (crack > 0f && x > 0.52f && x < 0.74f ? crack : 0f));
                s.Say(Jebal, from, whole * 0.97f, Tune, 0.95f + 0.35f * late, 0.18f + 0.35f * late, 0.07f + 0.05f * late);
            }

            // His mouth in the mat at the bottom of each bow.
            for (int i = 0; i < s.count; i++)
            {
                float bow = PrayerAct.Bow(i * Hop / (float)Rate);
                s.dull[i] = P01((bow - 0.55f) / 0.4f) * 0.92f;
            }

            var d = Speak(s, 1.07f, 0.16f, 5);
            /*bare*/

            // Asleep: one long snore, in jolts; the snort that ends it.
            Blow(d, 2.42f, 0.7f, t => 430f + 260f * t, 0.55f, t => 0.55f * P01(t * 5f) * P01((0.7f - t) * 7f) * (0.3f + 0.7f * (float)Math.Pow(0.5 + 0.5 * Math.Sin(Tau * (22f * t + 14f * t * t)), 2.0)), 21);
            Blow(d, PrayerAct.Snort - 0.02f, 0.2f, t => 900f + 1500f * t, 0.6f, t => 0.9f * P01(t * 60f) * P01((0.2f - t) * 12f) * (0.35f + 0.65f * (float)Math.Pow(0.5 + 0.5 * Math.Sin(Tau * 46f * t), 1.5)), 22);
            // Palms rubbed, there and back.
            {
                var dice = new Random(31);
                Ring r = default;
                r.Set(3600.0, 3000.0);
                int s0 = (int)((PrayerAct.One + 0.1f) * Rate), s1 = (int)(PrayerAct.Two * Rate);
                double low = 0.0;
                for (int i = s0; i < s1; i++)
                {
                    float t = i / (float)Rate;
                    float go = PrayerAct.Rub(t + 0.01f) - PrayerAct.Rub(t - 0.01f);   // (how fast they pass one another)
                    double w = r.Go(dice.NextDouble() * 2.0 - 1.0);
                    low += (w - low) * 0.2;
                    d[i] += (float)(w - low) * Math.Min(1f, Math.Abs(go) * 1.1f) * (0.3f + 0.25f * PrayerAct.Heat(t)) * (1f - 0.7f * PrayerAct.Bow(t));
                }
            }
            // "콩!"
            for (int i = 0; i < PrayerAct.BowCount; i++) Knock(d, PrayerAct.BangTime(i), 1.7f + 0.05f * i, i % 2 == 0 ? 236f : 224f);
            // The breath he draws, and what boils over in him: a hiss, then the whistle of a kettle.
            Blow(d, PrayerAct.Breath, 0.66f, t => 900f + 1900f * t, 0.5f, t => 0.42f * P01(t * 4f) * P01((0.66f - t) * 18f), 23);
            for (int i = 0; i < PrayerAct.PleaCount; i++)
                if (PrayerAct.GaspAfter(i))   // "히익!"
                    Blow(d, PrayerAct.Pleas[i] + PrayerAct.PleaLong[i] + 0.01f, PrayerAct.GaspLong - 0.03f, t => 1500f + 7500f * t, 0.42f, t => 0.5f * P01(t * 22f) * P01((PrayerAct.GaspLong - 0.03f - t) * 30f), 40 + i);
            float hot = 17.5f;
            Blow(d, hot, PrayerAct.Three - hot, t => 5200f, 0.9f, t => 0.1f * PrayerAct.Steam(hot + t) * (0.75f + 0.25f * (float)Math.Sin(Tau * 7f * t)), 24);
            // (Steam through a hole, not a flute: it wavers, and there is more air than tone in it.)
            const float Boil = 20.6f;
            float Pipe(float t) => 1050f + 1350f * (float)Math.Pow(P01(t / (PrayerAct.Three - Boil)), 1.6) + 45f * (float)Math.Sin(t * 41f) + 60f * (float)Math.Sin(t * 13f);
            Blow(d, Boil, PrayerAct.Three - Boil, Pipe, 0.045f, t => 0.15f * P01(t / 4f), 25);
            double turn = 0.0;
            for (int i = (int)(Boil * Rate); i < d.Length; i++)
            {
                float t = i / (float)Rate - Boil;
                turn += Pipe(t) / Rate;
                d[i] += (float)Math.Sin(Tau * turn) * 0.13f * P01(t / 4f) * (0.6f + 0.4f * (float)Math.Sin(t * 27f));
            }
            return Finish(d, 0.9f);
        }

        /// <summary>The end is not faded: it stops as if cut. Loud places are held down softly.</summary>
        static float[] Finish(float[] d, float most)
        {
            var size = new List<float>();
            for (int i = 0; i < d.Length; i += 37) size.Add(Math.Abs(d[i]));
            size.Sort();
            float loud = Math.Max(1e-5f, size[(int)(size.Count * 0.985f)]);
            for (int i = 0; i < d.Length; i++) d[i] = most * (float)Math.Tanh(d[i] / loud * 0.85);
            int n = Math.Min(220, d.Length / 2);
            for (int i = 0; i < n; i++) { d[i] *= i / (float)n; d[d.Length - 1 - i] *= i / (float)n; }
            return d;
        }

        /// <summary>Heard: "아~멘.", an octave lower than anything before, unhurried, as if it had been so all along.</summary>
        public static float[] Amen()
        {
            var s = new Score(2.1f, 12);
            float Wave(float t) => 1f + 0.013f * (float)Math.Sin(t * 33.0) * P01(t * 2f) + 0.006f * (float)Math.Sin(t * 12.7);   // (an old man's voice is never still)
            s.Say(new[] { Vowel(90f, 700f, 1200f, 2450f, 0.9f), Vowel(500f, 800f, 1180f, 2500f), Hum(100f, 1000f, 2200f, 0.6f), Vowel(60f, 430f, 1650f, 2400f), Vowel(420f, 510f, 1820f, 2480f), Hum(460f, 1550f, 2450f, 0.55f) }, 0.05f, 1.75f,
                x => (x < 0.4f ? 101f + 5f * x : 103f - 29f * P01((x - 0.4f) / 0.4f)) * Wave(x * 1.75f), 1f, 0.16f, 0.13f);
            Shape(s.voice, 0.05f, 1.75f, 0.09f, 0.55f);
            return Finish(Speak(s, 0.95f, 0.12f, 6), 0.9f);
        }

        /// <summary>In and out of a word gently.</summary>
        static void Shape(float[] v, float at, float seconds, float fadeIn, float fadeOut)
        {
            for (int i = 0; i < v.Length; i++)
            {
                float t = i * Hop / (float)Rate - at;
                v[i] *= P01(t / fadeIn) * P01((seconds - t) / fadeOut);
            }
        }

        /// <summary>Hit in the middle of it: "끄엑!!", squeezed, cracking upwards, cut off by his own throat.</summary>
        public static float[] Squawk()
        {
            var s = new Score(0.75f, 13);
            s.Say(new[] { Hiss(14f, 1900f, 0.9f, 1500f), Vowel(75f, 390f, 1500f, 2450f, 0.8f), Vowel(330f, 640f, 1950f, 2650f), Shut(20f, 2000f, 2700f, 0f) }, 0.05f, 0.45f,
                x => x < 0.2f ? 190f + 500f * x : x < 0.45f ? 290f + 640f * (x - 0.2f) : 450f - 420f * (x - 0.45f), 1f, 0.75f, 0.12f);
            var d = Speak(s, 1.1f, 0.05f, 7);
            Knock(d, 0.515f, 0.12f, 520f);
            return Finish(d, 0.95f);
        }
    }
}
