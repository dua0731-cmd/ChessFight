using System;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The sound of the practice yard's big keyboard, made in code (R890, user 11-28: "발로 치는 큰 건반 … 구현해",
    /// "특히 소리 부분에 있어서 신경 써"): no sound files, so nothing to license and every note in tune. Pure (no Unity
    /// types): the notes are worked out on another thread as the yard opens.
    /// A note is built the way a piano string sounds, not as a plain tone:
    ///   its partials are a little sharp of whole multiples (a stiff string: f_k = k f sqrt(1 + B k^2), more so higher up);
    ///   how loud each is follows where the hammer strikes (a seventh of the way along: every seventh partial is
    ///   missing) and falls off with its number, faster in the treble (a duller, rounder top);
    ///   each dies away in two stages - a quick drop, then a long ring - the high partials sooner than the low, so the
    ///   tone starts bright and mellows;
    ///   two or three strings a note, a fraction of a cent apart, so the note shimmers instead of standing still;
    ///   the hammer's knock at the start (a few milliseconds of soft noise);
    ///   and the room: a short reverb is part of each note, so a run of notes hangs together.
    /// Loudness is evened over the range (the bass a little fuller) and every note peaks the same, so chords do not clip.
    /// </summary>
    public static class PianoSynth
    {
        public const int Rate = 44100;
        /// <summary>The lowest key's note (C3) and how many keys (two octaves and the top C).</summary>
        public const int LowestMidi = 48, Keys = 25;
        public const float NoteSeconds = 3.6f, Peak = 0.5f;

        public static double Frequency(int midi) => 440.0 * Math.Pow(2.0, (midi - 69) / 12.0);

        /// <summary>One note, ready to play (mono, Rate samples a second).</summary>
        public static float[] Note(int midi)
        {
            int n = (int)(NoteSeconds * Rate);
            var dry = new double[n];
            double f0 = Frequency(midi);
            double high = Math.Min(1.0, Math.Max(0.0, (midi - LowestMidi) / (double)(Keys - 1)));   // 0 the bottom key .. 1 the top
            double stiff = 0.00012 + 0.00045 * high;
            double tilt = 1.05 + 0.55 * high;
            double ring = 2.0 - 0.95 * high;                        // s: how long the lowest partial's long stage lasts
            int strings = midi < 55 ? 2 : 3;
            double[] cents = { 0.0, 0.8, -0.6 };
            var random = new Random(midi * 7919 + 17);
            for (int k = 1; k <= 18; k++)
            {
                double fk = k * f0 * Math.Sqrt(1.0 + stiff * k * k);
                if (fk > 0.42 * Rate) break;
                double level = Math.Abs(Math.Sin(k * Math.PI / 7.3)) / Math.Pow(k, tilt);
                double life = ring / (1.0 + 0.18 * Math.Pow(k - 1, 1.25));
                double quick = Math.Exp(-1.0 / (life * 0.3 * Rate)), slow = Math.Exp(-1.0 / (life * 1.7 * Rate));
                for (int s = 0; s < strings; s++)
                {
                    double w = 2.0 * Math.PI * fk * Math.Pow(2.0, cents[s] / 1200.0) / Rate;
                    double phase = random.NextDouble() * 2.0 * Math.PI;
                    // A sine by its recurrence (two multiplies a sample, not a Math.Sin).
                    double a = Math.Sin(phase), b = Math.Sin(phase + w), twoCos = 2.0 * Math.Cos(w);
                    double first = 0.65 * level / strings, then = 0.35 * level / strings;
                    for (int i = 0; i < n; i++)
                    {
                        dry[i] += (first + then) * a;
                        double c = twoCos * b - a;
                        a = b; b = c;
                        first *= quick; then *= slow;
                    }
                }
            }
            // The hammer: a knock of soft noise, darker in the bass.
            double smooth = 0.12 + 0.2 * high, held = 0.0;
            int knock = (int)(0.03 * Rate);
            for (int i = 0; i < knock && i < n; i++)
            {
                held += smooth * (random.NextDouble() * 2.0 - 1.0 - held);
                dry[i] += 0.16 * held * Math.Exp(-i / (0.006 * Rate));
            }
            // Evened: a touch of treble taken off (a felt hammer, not a wire), no hum below the note, a clean start.
            double soft = 0.0, low = 0.0, cut = 1.0 - Math.Exp(-2.0 * Math.PI * 7500.0 / Rate), floor = 1.0 - Math.Exp(-2.0 * Math.PI * 28.0 / Rate);
            int rise = (int)(0.003 * Rate);
            double peak = 1e-9;
            for (int i = 0; i < n; i++)
            {
                soft += cut * (dry[i] - soft);
                low += floor * (soft - low);
                double v = soft - low;
                if (i < rise) v *= 0.5 - 0.5 * Math.Cos(Math.PI * i / rise);
                dry[i] = v;
                if (Math.Abs(v) > peak) peak = Math.Abs(v);
            }
            double gain = Peak * (1.0 - 0.14 * high) / peak;
            for (int i = 0; i < n; i++) dry[i] *= gain;
            return Room(dry, 0.17, 1.15);
        }

        /// <summary>The metronome's tick (the count-in before a recording): a short wooden knock, higher on the first beat.</summary>
        public static float[] Tick(bool first)
        {
            int n = (int)(0.09 * Rate);
            var dry = new double[n];
            double f = first ? 1568.0 : 1046.5;
            var random = new Random(first ? 3 : 5);
            for (int i = 0; i < n; i++)
            {
                double t = i / (double)Rate;
                dry[i] = 0.34 * Math.Sin(2.0 * Math.PI * f * t) * Math.Exp(-t / 0.012)
                         + 0.12 * Math.Sin(2.0 * Math.PI * f * 2.76 * t) * Math.Exp(-t / 0.005)
                         + 0.05 * (random.NextDouble() * 2.0 - 1.0) * Math.Exp(-t / 0.002);
            }
            return Room(dry, 0.08, 0.5);
        }

        // A small room round the sound (four combs and two all-passes: Schroeder's reverb), `wet` of it mixed in, its
        // ring lasting about `seconds`; the end faded so a note never stops with a click.
        static float[] Room(double[] dry, double wet, double seconds)
        {
            int n = dry.Length;
            int[] comb = { 1557, 1617, 1491, 1422 };
            int[] pass = { 556, 441 };
            var sum = new double[n];
            foreach (int delay in comb)
            {
                var line = new double[delay];
                double feedback = Math.Pow(10.0, -3.0 * delay / (seconds * Rate)), damp = 0.0;
                int at = 0;
                for (int i = 0; i < n; i++)
                {
                    double read = line[at];
                    damp += 0.35 * (read - damp);   // the room's walls take the top off each time round
                    line[at] = dry[i] + damp * feedback;
                    if (++at == delay) at = 0;
                    sum[i] += read;
                }
            }
            foreach (int delay in pass)
            {
                var line = new double[delay];
                int at = 0;
                for (int i = 0; i < n; i++)
                {
                    double read = line[at], input = sum[i];
                    line[at] = input + read * 0.5;
                    if (++at == delay) at = 0;
                    sum[i] = read - input * 0.5;
                }
            }
            var result = new float[n];
            int fade = (int)(0.12 * Rate);
            for (int i = 0; i < n; i++)
            {
                double v = dry[i] + wet * 0.25 * sum[i];
                if (i > n - fade) v *= (n - i) / (double)fade;
                result[i] = (float)v;
            }
            return result;
        }

        /// <summary>The pitch heard in a note's samples (Hz), by where it best matches itself a moment later - for the
        /// check that every key is in tune.</summary>
        public static double PitchOf(float[] samples, double expected)
        {
            int from = Rate / 10, length = Rate / 4;
            double period = Rate / expected, best = 0.0, bestLag = period;
            for (double lag = period * 0.94; lag <= period * 1.06; lag += 0.05)
            {
                int whole = (int)lag;
                double part = lag - whole, match = 0.0;
                for (int i = from; i < from + length; i++)
                    match += samples[i] * (samples[i + whole] * (1.0 - part) + samples[i + whole + 1] * part);
                if (match > best) { best = match; bestLag = lag; }
            }
            return Rate / bestLag;
        }
    }
}
