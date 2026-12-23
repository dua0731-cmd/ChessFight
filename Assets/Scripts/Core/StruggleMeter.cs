using System;

namespace ChessFight.Network
{
    /// <summary>
    /// R1155: the arithmetic of mashing out of a grab, apart from the physics so it can be checked without Unity. The
    /// numbers themselves are tunables (RagdollTuning, struggle*); RagdollPawn.Struggle asks here what one click is worth.
    /// </summary>
    public static class StruggleMeter
    {
        /// <summary>How many times harder the grip is with this many different pieces holding: 1 for one, and
        /// <paramref name="perExtra"/> more for each one beyond it, never over <paramref name="cap"/>. A piece's two hands
        /// are one captor; no known captor (the practice yard's eagle) counts as one.</summary>
        public static float Grip(int captors, float perExtra, float cap) =>
            Math.Min(Math.Max(1f, cap), 1f + Math.Max(0f, perExtra) * (Math.Max(1, captors) - 1));

        /// <summary>What one click adds to the meter (0..1).</summary>
        public static float Gain(float taps, float boost, float grip, bool tired) =>
            boost / (Math.Max(1f, taps) * Math.Max(1f, grip)) * (tired ? 0.5f : 1f);

        /// <summary>Clicks until free at a steady <paramref name="every"/> s a click; -1 when it leaks as fast as it fills.</summary>
        public static int Clicks(float gain, float every, float grace, float decay)
        {
            float meter = 0f, leak = Math.Max(0f, every - grace) * decay;
            for (int n = 1; n <= 1000; n++)
            {
                if (n > 1) meter = Math.Max(0f, meter - leak);
                meter += gain;
                if (meter >= 1f - 1e-4f) return n;
            }
            return -1;
        }
    }
}
