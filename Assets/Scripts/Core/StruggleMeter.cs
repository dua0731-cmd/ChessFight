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

        /// <summary>What a click adds to the rush of the mash (0..1), which runs down by 1 a second.</summary>
        public const float RushPerClick = 0.42f;

        /// <summary>How hard a click throws the body, N s: harder in a fast mash, with the bonuses for pulling away and
        /// jumping, and the nearer the way out the wilder (1.8 times at the end).</summary>
        public static float Shake(float shake, float rushBonus, float rush, float boost, float escape) =>
            shake * (1f + (rushBonus - 1f) * Clamp01(rush)) * boost * (1f + 0.8f * Clamp01(escape));

        static float Clamp01(float x) => Math.Min(1f, Math.Max(0f, x));

        // R1155 (dy 12-24): the other way out, by the repulsion the clicks really give. Every left click throws the body against
        // the grip; the impulses of those throws (N s, the very ones RagdollPawn puts on the body) add up, and past what the
        // hands on it can bear it is free. A throw comes from a body that has coiled up again, so clicking faster than that
        // wins less and less: the way out takes about as long for a macro as for a person mashing hard.

        /// <summary>The pace a throw is counted at full strength: six clicks a second.</summary>
        const float FullPace = 1f / 6f;

        /// <summary>How much of a full throw is in a body <paramref name="since"/> s after its last one: 1 at six clicks a
        /// second, less when faster, a quarter more at the most when slower.</summary>
        public static float Coil(float since, float windUp) =>
            windUp <= 0f ? 1f : Math.Min(1.25f, (float)((1 - Math.Exp(-Math.Max(0f, since) / windUp)) / (1 - Math.Exp(-FullPace / windUp))));

        /// <summary>One click's throw against the grip, N s: <paramref name="full"/> as coiled up as the body is, never over
        /// <paramref name="most"/>, and never so much that one captor, who bears <paramref name="captor"/> N s, could lose
        /// it before <paramref name="fastest"/> s of clicking.</summary>
        public static float Throw(float full, float since, float windUp, float most, float captor, float fastest) =>
            Math.Min(Math.Min(full * Coil(since, windUp), most), captor * Math.Min(Math.Max(0f, since), .25f) / Math.Max(.1f, fastest));

        /// <summary>How fast it bursts out (m/s): <paramref name="speed"/> out of one captor's hands, more the more was built up
        /// against a crowd's, never over <paramref name="most"/>.</summary>
        public static float Burst(float speed, float grip, float most) =>
            Math.Min(Math.Max(speed, most), speed * (float)Math.Sqrt(Math.Max(1f, grip)));

        // R1155 (dy 12-28): holding somebody takes the captor's stamina, the more the harder that one resists, and without any its hand opens. So
        // there are two ways out at once: the grip gives way to the repulsion, or the captor's breath gives out.

        /// <summary>What <paramref name="thrown"/> N s against the grip take of the stamina (s) of each of <paramref name="captors"/>, with
        /// <paramref name="perThousand"/> s for a thousand of them: the jerk is shared.</summary>
        public static float Tires(float thrown, float perThousand, int captors) => Math.Max(0f, thrown) * .001f * Math.Max(0f, perThousand) / Math.Max(1, captors);

        /// <summary>How near one is to being free, 0..1: by its own repulsion (<paramref name="escape"/>) and by the breath that the freshest of its
        /// captors has left (<paramref name="captorsLeft"/>), both at once. Every click shows, and it is full when either of the two is through.</summary>
        public static float WayOut(float escape, float captorsLeft) => 1f - (1f - Clamp01(escape)) * Clamp01(captorsLeft);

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
