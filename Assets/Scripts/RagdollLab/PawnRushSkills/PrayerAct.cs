using System;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1251: the prayer on one clock. dy 2026-12-31 04:52, of the comedy it had been for a night (dozing, knocking his forehead, steam):
    /// "비숍도 기도하는 게 너무 억지 개그야. 하나도 안 웃겨. 그냥 블라블라 하는 음성을 기도 음성이 그런 느낌으로 가도록 하고, 너무 행동도 너무 어거지로
    /// 과장돼가지고 그냥 성스럽게 기도하는 건데 웃기도록 하면 좋고". So nothing happens here but a prayer, in earnest: on his knees, the
    /// palms together, "블라블라블라…" low and even, phrase after phrase, his head bowed slowly at the end of each; after the second
    /// step he rises a little off the floor, and takes no notice of it. His body (RagdollPawn.Prayer.cs), the picture
    /// (PawnRushSkillFx.PrayerAltar.cs) and the voice (PawnRushSkillFx.PrayerHymn.cs) all read their moments here, so they fall
    /// together on every PC. Plain numbers, no Unity.
    /// </summary>
    public static class PrayerAct
    {
        /// <summary>Where the three parts end (s): the steps' own seconds (PrayerNumbers.one, two, three) as they are set.</summary>
        public const float One = 5f, Two = 15f, Three = 25f;

        /// <summary>The act's clock for so many seconds prayed (the numbers can be changed while playing).</summary>
        public static float At(float prayed, float one, float two, float three)
        {
            if (prayed <= one) return prayed / Math.Max(0.1f, one) * One;
            if (prayed <= two) return One + (prayed - one) / Math.Max(0.1f, two - one) * (Two - One);
            return Math.Min(Three, Two + (prayed - two) / Math.Max(0.1f, three - two) * (Three - Two));
        }

        static float Soft(float k) { k = k < 0f ? 0f : k > 1f ? 1f : k; return k * k * (3f - 2f * k); }

        /// <summary>What he says: when each phrase begins (s), how many "블라" it has, how far they are apart (s), and how long the last
        /// one is drawn out. Never two of the same length: a beat would make a song of it.</summary>
        public static readonly (float at, int words, float each, float last)[] Phrases =
        {
            (0.4f, 5, 0.34f, 0.84f), (3.02f, 4, 0.35f, 0.84f),
            (5.4f, 7, 0.33f, 0.88f), (8.72f, 5, 0.34f, 0.8f), (11.3f, 8, 0.32f, 0.98f),
            (15.3f, 6, 0.36f, 0.96f), (18.55f, 7, 0.34f, 0.86f), (21.95f, 5, 0.4f, 1.3f),
        };

        /// <summary>When the last "블라~" of a phrase begins, and when it has died away.</summary>
        public static float LastAt(int phrase) => Phrases[phrase].at + (Phrases[phrase].words - 1) * Phrases[phrase].each;
        public static float EndAt(int phrase) => LastAt(phrase) + Phrases[phrase].last;

        /// <summary>How far he is bowed (0 to 1): slowly down with the last word of each phrase, up again as the next begins.</summary>
        public static float Bow(float a)
        {
            float most = 0f;
            for (int i = 0; i < Phrases.Length; i++)
            {
                float low = LastAt(i) + 0.72f;
                most = Math.Max(most, a < low ? 1f - Soft((low - a) / 0.85f) : 1f - Soft((a - low - 0.12f) / 0.95f));
            }
            return most;
        }

        /// <summary>How high mat and all hang over the floor (m): from the second step on he rises, very slowly.</summary>
        public static float Lift(float a) => a <= Two ? 0f : 0.26f * Soft((a - Two) / 5f);

        /// <summary>The same once he has been heard, <paramref name="t"/> seconds after: back to the floor with his "아멘".</summary>
        public static float Sink(float t) => Lift(Three) * (1f - Soft((t - 0.25f) / 1.1f));
    }
}
