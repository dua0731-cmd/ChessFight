using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The snowball fight's sounds, made from numbers (R1159, YardSnow.Look.cs): snow squeezed together, a pat, a throw, a ball
    /// going to pieces, a stone knocking on wood and the bells of a snowman that is done; of the snow under the feet
    /// (R1159 ③, YardSnow.Steps.cs) a step, a landing and a slide; and the wind over it. One voice each, -1 .. 1.
    /// </summary>
    static class YardSnowSounds
    {
        static float Noise(System.Random dice) => (float)(dice.NextDouble() * 2.0 - 1.0);

        // How much of the last value a one-pole low pass keeps, for a corner at `hertz`.
        static float Keeps(float hertz, int rate) => Mathf.Exp(-2f * Mathf.PI * hertz / rate);

        // To the loudest it may be, its last few milliseconds let go to nothing (no click).
        static float[] Finish(float[] s, int rate, float loudest)
        {
            float top = 1e-4f;
            foreach (float v in s) top = Mathf.Max(top, Mathf.Abs(v));
            int tail = Mathf.Min(s.Length, rate / 120);
            for (int i = 0; i < s.Length; i++) s[i] *= loudest / top * Mathf.Min(1f, (s.Length - 1 - i) / (float)tail);
            return s;
        }

        /// <summary>Snow squeezed: a crackle of tiny grains under each squeeze, over a low creak.</summary>
        public static float[] Crunch(int rate, float seconds, int squeezes, System.Random dice)
        {
            var s = new float[(int)(rate * seconds)];
            float each = seconds / squeezes, low = 0f, high = 0f, grain = 0f;
            float softens = Keeps(5200f, rate), rumble = Keeps(420f, rate);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)rate, into = (t % each) / each;
                float press = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(into, .55f)), 2f);
                if (dice.NextDouble() < 1500.0 * press / rate) grain = .5f + (float)dice.NextDouble();
                grain *= 1f - 420f / rate;
                float n = Noise(dice);
                low = low * softens + n * (1f - softens);
                high = high * rumble + n * (1f - rumble);
                s[i] = (low - high) * grain * 2.2f + high * press * 1.1f;
            }
            return Finish(s, rate, .8f);
        }

        // One short ring in it: so high (Hz), gone at so many e-folds a second.
        static void Ring(float[] s, int rate, float at, float hertz, float fades, float loud, float phase)
        {
            int from = (int)(at * rate), to = Mathf.Min(s.Length, from + (int)(5f / fades * rate));
            float turn = 2f * Mathf.PI * hertz / rate, keeps = Mathf.Exp(-fades / rate);
            for (int i = from; i < to; i++, loud *= keeps) s[i] += loud * Mathf.Sin(phase + turn * (i - from));
        }

        // How hard a foot presses, so far into the press (0 .. 1): down quickly, off slowly.
        static float Press(float share) => Mathf.Min(1f, share / .12f) * Mathf.Pow(1f - share, 1.3f);

        // A press: hundreds of grains break one after another, each a ring of a millisecond or two, over the hush of all the others.
        static void Grains(float[] s, int rate, float begins, float lasts, float loud, float low, float high, System.Random dice)
        {
            int many = (int)(lasts * 1700f);
            for (int i = 0; i < many; i++)
            {
                float share = Mathf.Pow((float)dice.NextDouble(), 1.4f), one = (float)dice.NextDouble();
                float hertz = low * Mathf.Pow(high / low, (float)dice.NextDouble());
                // A few loud ones among many small ones.
                Ring(s, rate, begins + lasts * share, hertz, hertz * Mathf.Lerp(.35f, .8f, (float)dice.NextDouble()), loud * Press(share) * (.12f + one * one * one), 6.28f * (float)dice.NextDouble());
            }
            float wide = 0f, under = 0f, keepsWide = Keeps(3000f, rate), keepsUnder = Keeps(380f, rate);
            for (int i = (int)(begins * rate), to = Mathf.Min(s.Length, i + (int)(lasts * rate)), from = i; i < to; i++)
            {
                float n = Noise(dice);
                wide = wide * keepsWide + n * (1f - keepsWide);
                under = under * keepsUnder + n * (1f - keepsUnder);
                s[i] += (wide - under) * loud * 1.2f * Press((i - from) / (float)(to - from));
            }
        }

        // Packed snow creaks: it sticks and slips, quicker and quicker, and every slip rings in the foot.
        static void Creak(float[] s, int rate, float begins, float lasts, float loud, System.Random dice)
        {
            for (float t = 0f; t < lasts;)
            {
                float share = t / lasts, swell = Mathf.Sin(Mathf.PI * Mathf.Pow(share, .8f)) * loud * Mathf.Lerp(.7f, 1f, (float)dice.NextDouble()), up = 1f + .16f * share;
                Ring(s, rate, begins + t, 640f * up, 190f, swell, 0f);
                Ring(s, rate, begins + t, 1420f * up, 330f, swell * .6f, 1f);
                Ring(s, rate, begins + t, 2650f * up, 620f, swell * .35f, 2f);
                t += 1f / (Mathf.Lerp(58f, 104f, share) * Mathf.Lerp(.88f, 1.12f, (float)dice.NextDouble()));
            }
        }

        /// <summary>A foot in the snow: walking it rolls from the heel to the toes (<paramref name="presses"/> 2), running it comes
        /// down once (1). <paramref name="creaks"/>: how much it creaks.</summary>
        public static float[] Step(int rate, float seconds, int presses, float creaks, System.Random dice)
        {
            var s = new float[(int)(rate * seconds)];
            float first = presses > 1 ? seconds * .45f : seconds * .85f;
            Grains(s, rate, 0f, first, 1.7f, 700f, 4800f, dice);
            if (presses > 1) Grains(s, rate, seconds * .4f, seconds * .54f, 1.35f, 850f, 5400f, dice);
            Creak(s, rate, presses > 1 ? seconds * .42f : seconds * .12f, presses > 1 ? seconds * .4f : seconds * .5f, creaks, dice);
            Ring(s, rate, 0f, 96f, 34f, .5f, 0f);
            Ring(s, rate, .004f, 210f, 60f, .5f, 0f);
            return Finish(s, rate, .8f);
        }

        /// <summary>Down into it with both feet: a soft deep thump, all the snow under them pressed at once, and what flew up
        /// coming down again.</summary>
        public static float[] Land(int rate, System.Random dice)
        {
            var s = new float[(int)(rate * .46f)];
            Grains(s, rate, 0f, .22f, 2.4f, 500f, 3800f, dice);
            Grains(s, rate, .13f, .32f, .7f, 1600f, 6500f, dice);
            Creak(s, rate, .03f, .1f, .35f, dice);
            float low = 0f, keeps = Keeps(360f, rate), turn = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)rate;
                low = low * keeps + Noise(dice) * (1f - keeps);
                turn += (44f + 52f * Mathf.Exp(-t * 24f)) / rate;
                s[i] += 7f * low * Mathf.Exp(-t * 24f) + 1.5f * Mathf.Sin(2f * Mathf.PI * turn) * Mathf.Exp(-t * 17f);
            }
            return Finish(s, rate, .9f);
        }

        /// <summary>Feet, or a body, that slide through it.</summary>
        public static float[] Slide(int rate, System.Random dice)
        {
            var s = new float[(int)(rate * .42f)];
            Grains(s, rate, 0f, .4f, .8f, 900f, 5600f, dice);
            float wide = 0f, under = 0f, keepsUnder = Keeps(520f, rate);
            for (int i = 0; i < s.Length; i++)
            {
                float share = i / (float)s.Length, swell = Mathf.Sin(Mathf.PI * Mathf.Pow(share, .55f)), keepsWide = Keeps(Mathf.Lerp(4200f, 1500f, share), rate), n = Noise(dice);
                wide = wide * keepsWide + n * (1f - keepsWide);
                under = under * keepsUnder + n * (1f - keepsUnder);
                s[i] += (wide - under) * swell * 1.6f;
            }
            return Finish(s, rate, .7f);
        }

        /// <summary>A breath of wind over open snow: a hush that swells, brightens and sinks again.</summary>
        public static float[] Gust(int rate, float seconds, System.Random dice)
        {
            var s = new float[(int)(rate * seconds)];
            float soft = 0f, low = 0f, band = 0f, keeps = Keeps(1700f, rate);
            for (int i = 0; i < s.Length; i++)
            {
                float share = i / (float)s.Length, swell = Mathf.Sin(Mathf.PI * share);
                swell *= swell;
                // A band of the noise, that wanders up with it and back.
                float hertz = 230f + 360f * swell + 45f * Mathf.Sin(share * 21f), f = 2f * Mathf.Sin(Mathf.PI * hertz / rate);
                soft = soft * keeps + Noise(dice) * (1f - keeps);
                low += f * band;
                band += f * (soft - low - .6f * band);
                s[i] = (band + .4f * soft) * swell;
            }
            return Finish(s, rate, .6f);
        }

        /// <summary>A pat on a packed ball: a short dull tap with a little grit.</summary>
        public static float[] Pat(int rate, System.Random dice)
        {
            var s = new float[(int)(rate * .13f)];
            float low = 0f, keeps = Keeps(1900f, rate);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)rate;
                low = low * keeps + Noise(dice) * (1f - keeps);
                s[i] = low * 2.4f * Mathf.Exp(-t * 48f) + .55f * Mathf.Sin(2f * Mathf.PI * (150f * t - 260f * t * t)) * Mathf.Exp(-t * 34f);
            }
            return Finish(s, rate, .75f);
        }

        /// <summary>An arm through the air.</summary>
        public static float[] Whoosh(int rate, System.Random dice)
        {
            var s = new float[(int)(rate * .24f)];
            float a = 0f, b = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float share = i / (float)s.Length, swell = Mathf.Sin(Mathf.PI * Mathf.Pow(share, .7f));
                float keeps = Keeps(500f + 1900f * swell, rate), under = Keeps(260f, rate);
                a = a * keeps + Noise(dice) * (1f - keeps);
                b = b * under + a * (1f - under);
                s[i] = (a - b) * swell * swell;
            }
            return Finish(s, rate, .6f);
        }

        /// <summary>A ball goes to pieces on something: a soft thump and a spray of grit.</summary>
        public static float[] Thud(int rate, System.Random dice)
        {
            var s = new float[(int)(rate * .3f)];
            float low = 0f, wide = 0f, turn = 0f;
            float dull = Keeps(1300f, rate), grit = Keeps(4600f, rate);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)rate, n = Noise(dice);
                low = low * dull + n * (1f - dull);
                wide = wide * grit + n * (1f - grit);
                turn += (62f + 95f * Mathf.Exp(-t * 30f)) / rate;
                float spray = Mathf.Exp(-t * 17f) * (dice.NextDouble() < .4 ? 1f : .35f);
                s[i] = .95f * Mathf.Sin(2f * Mathf.PI * turn) * Mathf.Exp(-t * 26f) + 2.6f * low * Mathf.Exp(-t * 32f) + .75f * wide * spray;
            }
            return Finish(s, rate, .9f);
        }

        /// <summary>A snowman is done: three small bells, one after the other, each a little higher.</summary>
        public static float[] Chime(int rate)
        {
            var s = new float[(int)(rate * .9f)];
            float[] bells = { 1046.5f, 1318.5f, 1568f }, at = { 0f, .085f, .17f };
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)rate, v = 0f;
                for (int k = 0; k < bells.Length; k++)
                {
                    float since = t - at[k];
                    if (since < 0f) continue;
                    float turn = 2f * Mathf.PI * bells[k] * since, soft = Mathf.Min(1f, since * 400f);
                    v += soft * (Mathf.Sin(turn) * Mathf.Exp(-since * 6f) + .35f * Mathf.Sin(turn * 2.76f) * Mathf.Exp(-since * 14f) + .12f * Mathf.Sin(turn * 5.4f) * Mathf.Exp(-since * 30f));
                }
                s[i] = v;
            }
            return Finish(s, rate, .5f);
        }

        /// <summary>A stone against wood: a hard knock with a short ring.</summary>
        public static float[] Clack(int rate, System.Random dice)
        {
            var s = new float[(int)(rate * .17f)];
            float[] tones = { 1180f, 1930f, 3140f, 4420f }, fades = { 46f, 60f, 85f, 120f }, loud = { 1f, .75f, .45f, .25f };
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)rate, v = Noise(dice) * Mathf.Exp(-t * 900f) * .9f;
                for (int k = 0; k < tones.Length; k++) v += loud[k] * Mathf.Sin(2f * Mathf.PI * tones[k] * t) * Mathf.Exp(-t * fades[k]);
                v += .8f * Mathf.Sin(2f * Mathf.PI * 240f * t) * Mathf.Exp(-t * 55f);
                s[i] = v;
            }
            return Finish(s, rate, .85f);
        }
    }
}
