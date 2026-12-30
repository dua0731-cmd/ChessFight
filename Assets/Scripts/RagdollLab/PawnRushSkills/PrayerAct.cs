using System;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1251: the prayer as a small comedy on one clock (dy 2026-12-30 22:08, of the choir it had: "너무 노래다. 좀 안 웃기고 너무 과한 것 같아. 기도
    /// 컨셉을 더 잘 살리면서 모션도 웃기고 사운드도 웃기게"). The bishop alone, and no music: he mumbles, nods off, wakes with a snort and
    /// looks round whether anybody saw it; then he begs ("주세요주세요"), rubbing his palms, his forehead on the mat again and again,
    /// faster and faster; then "제발제발제발!", shaking all over, steam whistling out of him - and heard, not a sound, a solemn "아멘",
    /// a "땡". His body (RagdollPawn.Prayer.cs), the picture (PawnRushSkillFx.PrayerAltar.cs) and the voice (PrayerSpeech) all read
    /// their moments here, so they fall together on every PC. Plain numbers, no Unity.
    /// </summary>
    public static class PrayerAct
    {
        /// <summary>Where the three acts end (s): the steps' own seconds (PrayerNumbers.one, two, three) as they are set.</summary>
        public const float One = 5f, Two = 15f, Three = 25f;

        /// <summary>The act's clock for so many seconds prayed (the numbers can be changed while playing).</summary>
        public static float At(float prayed, float one, float two, float three)
        {
            if (prayed <= one) return prayed / Math.Max(0.1f, one) * One;
            if (prayed <= two) return One + (prayed - one) / Math.Max(0.1f, two - one) * (Two - One);
            return Math.Min(Three, Two + (prayed - two) / Math.Max(0.1f, three - two) * (Three - Two));
        }

        static float Mix(float a, float b, float k) => a + (b - a) * (k < 0f ? 0f : k > 1f ? 1f : k);
        static float Soft(float k) { k = k < 0f ? 0f : k > 1f ? 1f : k; return k * k * (3f - 2f * k); }

        // ---------------------------------------------------------------- act 1: mumbling

        /// <summary>He nods off; the snort that wakes him; a look to the left, one to the right; on he goes, as if nothing had been.</summary>
        public const float NodOff = 1.75f, Snort = 3.12f, LookLeft = 3.38f, LookRight = 3.8f, Again = 4.2f;

        /// <summary>When each "웅얼" of the first act begins and how fast it is said (1: its own length).</summary>
        public static readonly (float at, float fast, float note)[] Mumbles =
        {
            (0.1f, 1f, 1f), (0.38f, 1f, 1f), (0.68f, 1f, 1.06f), (0.96f, 1f, 0.92f), (1.28f, 0.95f, 1f), (1.58f, 0.8f, 0.9f), (1.98f, 0.45f, 0.78f),
            (4.2f, 1.75f, 1.25f), (4.36f, 1.75f, 1.25f), (4.52f, 1.75f, 1.3f), (4.68f, 1.8f, 1.3f), (4.84f, 1.8f, 1.2f),
        };

        /// <summary>How far his head has sunk in sleep (0 to 1).</summary>
        public static float Doze(float a) => a < NodOff || a > Snort + 0.1f ? 0f : a < Snort ? Soft((a - NodOff) / 1.1f) * (0.92f + 0.08f * (float)Math.Sin(a * 9f)) : 1f - (a - Snort) / 0.1f;
        /// <summary>The start he gives as he wakes (0 to 1).</summary>
        public static float Start(float a) => a < Snort || a > Snort + 0.4f ? 0f : 1f - Soft((a - Snort) / 0.4f);
        /// <summary>His head turned aside to see who is about: -1 left, 1 right.</summary>
        public static float Peek(float a) => a < LookLeft || a > Again + 0.12f ? 0f
            : a < LookRight ? -Soft((a - LookLeft) / 0.1f) : Mix(-1f, 1f, Soft((a - LookRight) / 0.13f)) * (1f - Soft((a - Again) / 0.12f));

        // ---------------------------------------------------------------- act 2: begging

        public const int BowCount = 13;
        /// <summary>When each bow begins; the last number: when the last one is over.</summary>
        public static readonly float[] Bows = MakeBows();
        /// <summary>The part of a bow at which the forehead meets the mat.</summary>
        public const float Bang = 0.42f;

        static float[] MakeBows()
        {
            var b = new float[BowCount + 1];
            b[0] = One + 0.22f;
            for (int i = 0; i < BowCount; i++) b[i + 1] = b[i] + Mix(1.03f, 0.465f, i / (BowCount - 1f));
            return b;
        }

        /// <summary>Which bow he is in and how far through it (0 to 1); false outside the second act.</summary>
        public static bool BowAt(float a, out int i, out float through)
        {
            i = 0;
            through = 0f;
            if (a < Bows[0] || a >= Bows[BowCount]) return false;
            while (a >= Bows[i + 1]) i++;
            through = (a - Bows[i]) / (Bows[i + 1] - Bows[i]);
            return true;
        }

        public static float BangTime(int i) => Bows[i] + (Bows[i + 1] - Bows[i]) * Bang;

        /// <summary>How far down he is bowed: 0 upright, 1 the forehead on the mat.</summary>
        public static float Bow(float a)
        {
            if (!BowAt(a, out _, out float k)) return 0f;
            return k < Bang ? k / Bang * (k / Bang) : 1f - Soft((k - Bang - 0.04f) / (0.9f - Bang));
        }

        /// <summary>His palms rubbing: -1 to 1, quicker with the act.</summary>
        public static float Rub(float a) => a < One + 0.1f || a > Two ? 0f : (float)Math.Sin(RubTurns(a) * Math.PI * 2.0);
        static double RubTurns(float a) { double t = a - One; return 5.5 * t + 0.32 * t * t; }

        /// <summary>How hot his palms are: smoke from 0, a flame from 1.</summary>
        public static float Heat(float a) => a < 8.5f ? 0f : a < 13.2f ? (a - 8.5f) / 4.7f : 1f;

        // ---------------------------------------------------------------- act 3: pleading

        /// <summary>He draws his breath, and then it bursts out of him.</summary>
        public const float Breath = Two + 0.05f, Burst = Two + 0.78f;
        public const int PleaCount = 28;
        /// <summary>When each "제발" begins and how long it is; the last number: when the last one is over. Every seventh or so he runs out
        /// of air: a gasp, and on.</summary>
        public static readonly float[] Pleas = new float[PleaCount + 1], PleaLong = new float[PleaCount];
        public const float GaspLong = 0.24f;

        public static bool GaspAfter(int i) => i == 6 || i == 13 || i == 20 || i == 26;

        static PrayerAct()
        {
            // (Never quite even: a beat would make a song of it.)
            float at = Burst;
            for (int i = 0; i < PleaCount; i++)
            {
                Pleas[i] = at;
                PleaLong[i] = Mix(0.44f, 0.182f, i / (PleaCount * 0.8f)) * (1f + 0.09f * (float)Math.Sin(i * 2.4f));
                at += PleaLong[i] + (GaspAfter(i) ? GaspLong : 0f);
            }
            Pleas[PleaCount] = at;
        }

        public static int PleaAt(float a)
        {
            int i = -1;
            while (i + 1 < PleaCount && a >= Pleas[i + 1]) i++;
            return i;
        }

        /// <summary>How hard he shakes (0 to 1), how much steam he has up (0 to 1).</summary>
        public static float Shake(float a) => a < Burst ? 0f : 0.18f + 0.82f * Soft((a - Burst) / (Three - Burst));
        public static float Steam(float a) => a < 17.5f ? 0f : (a - 17.5f) / (Three - 17.5f);

        /// <summary>How high mat and all hang over the floor (m): it hops at each bang of the forehead, and in the third act it is up.</summary>
        public static float Lift(float a)
        {
            if (a >= Two) return 0.3f * Soft((a - Two) / 1.5f) + 0.02f * (float)Math.Sin(a * 2.2f);
            if (!BowAt(a, out int i, out float k) || k < Bang) return 0f;
            float t = (k - Bang) / (1f - Bang);
            return (0.02f + 0.007f * i) * 4f * t * (1f - t);
        }
    }
}
