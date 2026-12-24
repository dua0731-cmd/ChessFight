using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The snowball fight's sounds, made from numbers (R1159, YardSnow.Look.cs): snow squeezed together, a pat, a throw, a ball
    /// going to pieces, a stone knocking on wood and the bells of a snowman that is done. Each is a second at most, one voice,
    /// -1 .. 1.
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
