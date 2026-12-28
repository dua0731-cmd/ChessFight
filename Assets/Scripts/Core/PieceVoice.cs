using System;
using System.Collections.Generic;

namespace ChessFight.Network
{
    // R1193: the voice everyone outside my party and team hears (Docs/Architecture/UI.md "전체 음성 채팅"): how something was
    // said - loudness, pitch, rhythm, laughing, screaming - and never what was said. dy listened to it as a web trial first
    // (12-26); all but the hum (HumVoice) is that trial's code, so the numbers here are its numbers.
    //
    // The speaker's PC only listens (TalkEar): every 10 ms how loud, how high, voiced or not, and whether a syllable starts.
    // These readings are all that leaves it. The listener's PC makes the voice of them (IPieceVoice), in the kind its player
    // chose, one sample at a time and about 30 ms late.
    public enum PieceVoiceKind : byte
    {
        Feel = 0,   // 감정 옹알이: the piece babbles made-up syllables, a hum of the speaker's own melody softly under it
        Taps = 1,   // 체스 톡톡: the piece knocks on a wooden board, moving through its notes the way it moves on the board
    }

    public interface IPieceVoice
    {
        // A reading every PieceVoices.Hop samples, then the samples.
        void Hear(TalkReading talk);
        double Step();
    }

    // What somebody's voice was like for 10 ms, in two bytes. default: nothing is said.
    public readonly struct TalkReading
    {
        // Loudness in steps of 0.74 dB, pitch in steps of a seventh of a semitone.
        const double Softest = -46, Lowest = 70, Octaves = 3.2;
        const int Levels = 63, Pitches = 255;
        public readonly ushort Bits;

        public TalkReading(ushort bits) => Bits = bits;

        public TalkReading(double level, double pitch, bool voiced, bool onset)
        {
            int l = level > 0 ? Step(20 * Math.Log10(level) - Softest, -Softest, Levels) : 0, p = pitch > 0 ? Step(VoiceMath.Log2(pitch / Lowest), Octaves, Pitches) : 0;
            Bits = (ushort)(l | p << 6 | (voiced ? 1 << 14 : 0) | (onset ? 1 << 15 : 0));
        }

        static int Step(double v, double most, int steps) => 1 + (int)VoiceMath.Round(VoiceMath.Clamp(v / most, 0, 1) * (steps - 1));

        // Root mean square, 0..1; 0 when nothing is said.
        public double Level { get { int l = Bits & Levels; return l == 0 ? 0 : Math.Pow(10, (Softest - Softest * (l - 1) / (Levels - 1)) / 20); } }
        // Hz; 0 when there is none.
        public double Pitch { get { int p = Bits >> 6 & Pitches; return p == 0 ? 0 : Lowest * Math.Pow(2, Octaves * (p - 1) / (Pitches - 1)); } }
        public bool Voiced => (Bits & 1 << 14) != 0;
        public bool Onset => (Bits & 1 << 15) != 0;

        // The same for longer, no new syllable.
        public TalkReading Again() => new TalkReading((ushort)(Bits & ~(1 << 15)));

        // And softer: in place of one that was lost on the way after this one.
        public TalkReading Fading()
        {
            int l = Math.Max(0, (Bits & Levels) - 3);
            return new TalkReading((ushort)(l == 0 ? 0 : Bits & ~(Levels | 1 << 15) | l));
        }
    }

    // The speaker's side: sound in, readings out.
    public sealed class TalkEar
    {
        readonly PieceEar ear = new PieceEar(PieceVoices.Rate);

        // 16-bit PCM at PieceVoices.Rate; how many readings there are in `into`.
        public int Hear(byte[] pcm16, int bytes, double gain, TalkReading[] into)
        {
            int n = 0;
            for (int i = 0; i + 1 < bytes; i += 2)
            {
                if (!ear.Feed(VoiceMath.Clamp((short)(pcm16[i] | pcm16[i + 1] << 8) / 32768.0 * gain, -1, 1)) || n == into.Length) continue;
                into[n++] = new TalkReading(ear.Level, ear.Pitch, ear.Voiced, ear.Onset);
            }
            return n;
        }
    }

    public static class PieceVoices
    {
        // The rate the voices run at: speech has little above 12 kHz, and it is half the work of 48 kHz.
        public const int Rate = 24000;
        // A reading of the talk stands for this many samples (10 ms).
        public const int Hop = Rate / 100;

        // `bank`: the piece's syllables (BankName), needed for Feel only; without them Feel falls back to the taps.
        // `tone`, -1..1: a little lower or higher, so that two players of one piece can be told apart.
        public static IPieceVoice Make(PieceVoiceKind kind, PieceKind piece, SyllableBank bank, double tone = 0, int rate = Rate) =>
            kind == PieceVoiceKind.Feel && bank != null ? (IPieceVoice)new FeelVoice(rate, piece, bank) : new TapVoice(rate, piece, tone);

        public static string BankName(PieceKind piece) => "PieceVoice/talk_" + piece.ToString().ToLowerInvariant();

        // Brings the six pieces to one loudness (the same lines through each, the limiter in PieceVoiceOutput included):
        // Feel to -19.5 LUFS, Taps to -20. As they came out of the web trial they lay up to 3 dB apart.
        public static double Gain(PieceVoiceKind kind, PieceKind piece) =>
            kind == PieceVoiceKind.Feel ? FeelGain[Index(piece)] : TapGain[Index(piece)];

        internal static int Index(PieceKind piece)
        {
            switch (piece)
            {
                case PieceKind.Knight: return 1;
                case PieceKind.Bishop: return 2;
                case PieceKind.Rook: return 3;
                case PieceKind.Queen: return 4;
                case PieceKind.King: return 5;
                default: return 0;
            }
        }

        static readonly double[] FeelGain = { 1.04, 1.11, 1.01, 1.34, 1.01, 1.10 };
        static readonly double[] TapGain = { 1.58, 1.41, 1.35, 1.11, 1.56, 1.03 };
    }

    // A piece's syllables: short clips of one voice at a few pitches, each with a stretch that can be held.
    public sealed class SyllableBank
    {
        public const uint Magic = 0x31425650;   // "PVB1"

        public struct Clip { public int Syllable, Hz, Start, Length, LoopStart, LoopEnd; }

        public int Rate { get; private set; }
        public int Syllables { get; private set; }
        public Clip[] Clips { get; private set; }
        public float[] Data { get; private set; }

        // "PVB1", rate, how many clips, six numbers for each, how many samples, 16-bit samples; null when it is not that.
        public static SyllableBank Read(byte[] b)
        {
            if (b == null || b.Length < 16 || BitConverter.ToUInt32(b, 0) != Magic) return null;
            int rate = BitConverter.ToInt32(b, 4), n = BitConverter.ToInt32(b, 8), at = 12;
            if (rate < 8000 || rate > 48000 || n <= 0 || n > 4096 || b.Length < at + n * 24 + 4) return null;
            var clips = new Clip[n];
            for (int i = 0; i < n; i++, at += 24)
                clips[i] = new Clip
                {
                    Syllable = BitConverter.ToInt32(b, at), Hz = BitConverter.ToInt32(b, at + 4), Start = BitConverter.ToInt32(b, at + 8),
                    Length = BitConverter.ToInt32(b, at + 12), LoopStart = BitConverter.ToInt32(b, at + 16), LoopEnd = BitConverter.ToInt32(b, at + 20),
                };
            int samples = BitConverter.ToInt32(b, at);
            at += 4;
            if (samples <= 0 || b.Length < at + samples * 2) return null;
            var data = new float[samples + 2];
            for (int i = 0; i < samples; i++) data[i] = (short)(b[at + 2 * i] | b[at + 2 * i + 1] << 8) / 32768f;
            int syllables = 0;
            foreach (var c in clips)
            {
                if (c.Hz <= 0 || c.Start < 0 || c.LoopStart < 0 || c.LoopEnd <= c.LoopStart + 1 || c.Start + c.LoopEnd + 1 >= data.Length) return null;
                syllables = Math.Max(syllables, c.Syllable + 1);
            }
            return new SyllableBank { Rate = rate, Clips = clips, Data = data, Syllables = syllables };
        }
    }

    // The same numbers on every machine (xorshift).
    sealed class VoiceDice
    {
        uint s;
        public VoiceDice(uint seed) => s = seed == 0 ? 1 : seed;
        public double Next()
        {
            s ^= s << 13;
            s ^= s >> 17;
            s ^= s << 5;
            return s / 4294967296.0;
        }
    }

    static class VoiceMath
    {
        public const double Tau = Math.PI * 2;
        public static double Clamp(double v, double a, double b) => v < a ? a : v > b ? b : v;
        public static double Log2(double v) => Math.Log(v) / Ln2;
        static readonly double Ln2 = Math.Log(2);
        public static double Round(double v) => Math.Floor(v + .5);
    }

    // Two-pole filter whose centre may move: Run gives the low part, Band and High the others.
    sealed class SweepFilter
    {
        readonly double sr;
        double a, b, g, k, h;

        public double Band { get; private set; }

        public SweepFilter(double rate, double f = 1000, double q = .7)
        {
            sr = rate;
            Set(f, q);
        }

        public void Set(double f, double q)
        {
            g = Math.Tan(Math.PI * Math.Min(f, sr * .45) / sr);
            k = 1 / q;
            h = 1 / (1 + g * (g + k));
        }

        public double Run(double x)
        {
            double v3 = x - b, v1 = h * (a + g * v3), v2 = b + g * v1;
            a = 2 * v1 - a;
            b = 2 * v2 - b;
            Band = v1;
            return v2;
        }

        public double High(double x)
        {
            Run(x);
            return x - b - k * Band;
        }
    }

    // A small room: four echo lines feeding each other.
    sealed class EchoRoom
    {
        static readonly double[] Lengths = { .0113, .0149, .0191, .0233 };
        readonly float[][] line = new float[4][];
        readonly int[] at = new int[4];
        readonly double[] z = new double[4], v = new double[4];
        readonly double back, damp;

        public EchoRoom(double rate, double size, double feedback, double damping)
        {
            for (int i = 0; i < 4; i++) line[i] = new float[(int)VoiceMath.Round(Lengths[i] * rate * size)];
            back = feedback;
            damp = damping;
        }

        public double Run(double x)
        {
            for (int i = 0; i < 4; i++) v[i] = line[i][at[i]];
            double s = (v[0] + v[1] + v[2] + v[3]) * .5, w = 0;
            for (int i = 0; i < 4; i++)
            {
                z[i] += damp * (v[i] - s - z[i]);
                line[i][at[i]] = (float)(x + z[i] * back);
                if (++at[i] == line[i].Length) at[i] = 0;
                w += (i & 1) != 0 ? -v[i] : v[i];
            }
            return w * .5;
        }
    }

    // Listens every 10 ms: loudness, pitch, voiced or not, and whether a syllable has just started.
    sealed class PieceEar
    {
        static readonly double[] Bands = { 260, 480, 850, 1450, 2300, 3300 };
        readonly int dec, hop, win, minLag, maxLag;
        readonly double r, smooth, softest;
        readonly float[] buf, ns;
        readonly double[] lp = new double[3], hist = new double[3], move = new double[3];
        readonly double[] bg = new double[6], bk = new double[6], bh = new double[6], ba = new double[6], bb = new double[6], be = new double[6];
        readonly double[][] past = new double[5][];
        int pastCount, k, n, since = 99;
        double hpx, hpy, floor = 1e-4, low = 1e-4;
        bool wasVoiced;

        public double Level { get; private set; }
        public double Pitch { get; private set; }
        public bool Voiced { get; private set; }
        public bool Onset { get; private set; }
        // How much there is of each of the six bands.
        public readonly double[] Power = new double[6];
        // The quietest it lately was: the room and the microphone's own hiss between the words.
        public double Floor => floor;

        // `quietest`: what is softer than this is nothing, however still the room is.
        public PieceEar(double sr, double quietest = .006)
        {
            softest = quietest;
            dec = Math.Max(1, (int)VoiceMath.Round(sr / 12000));
            r = sr / dec;
            hop = (int)VoiceMath.Round(r * .01);
            win = (int)VoiceMath.Round(r * .022);
            maxLag = (int)VoiceMath.Round(r / 75);
            minLag = (int)Math.Floor(r / 620);
            buf = new float[win + maxLag + hop];
            ns = new float[maxLag + 2];
            smooth = 1 - Math.Exp(-VoiceMath.Tau * 3800 / sr);
            for (int i = 0; i < 6; i++)
            {
                double f = Bands[i];
                bg[i] = Math.Tan(Math.PI * Math.Min(f, r * .45) / r);
                bk[i] = .55;
                bh[i] = 1 / (1 + bg[i] * (bg[i] + bk[i]));
            }
            for (int i = 0; i < past.Length; i++) past[i] = new double[6];
        }

        // True when there is a new reading.
        public bool Feed(double x)
        {
            double y = x;
            for (int i = 0; i < 3; i++) { lp[i] += smooth * (y - lp[i]); y = lp[i]; }
            if (++k < dec) return false;
            k = 0;
            double h = y - hpx + .965 * hpy;   // no rumble under about 70 Hz
            hpx = y;
            hpy = h;
            buf[buf.Length - hop + n] = (float)h;
            for (int i = 0; i < 6; i++)
            {
                double v3 = h - bb[i], v1 = bh[i] * ba[i] + bg[i] * bh[i] * v3, v2 = bb[i] + bg[i] * v1;
                ba[i] = 2 * v1 - ba[i];
                bb[i] = 2 * v2 - bb[i];
                double v = v1 * bk[i];
                be[i] += v * v;
            }
            if (++n < hop) return false;
            n = 0;
            Measure();
            Array.Copy(buf, hop, buf, 0, buf.Length - hop);
            return true;
        }

        void Measure()
        {
            int end = buf.Length, start = end - win, crossings = 0;
            double e = 0;
            for (int i = start; i < end; i++)
            {
                e += (double)buf[i] * buf[i];
                if ((buf[i] >= 0) != (buf[i - 1] >= 0)) crossings++;
            }
            double rms = Math.Sqrt(e / win);
            floor = rms < floor ? floor * .9 + rms * .1 : floor * 1.0015 + 1e-7;
            double gate = Math.Max(softest, floor * 3.2);
            // Pitch: how alike the sound is to itself a few samples earlier.
            double best = 0, lag = 0, max = 0;
            if (rms > gate * .7)
            {
                for (int l = minLag; l <= maxLag; l++)
                {
                    double ac = 0, m = 0;
                    for (int i = start; i < end; i++)
                    {
                        double a = buf[i], b = buf[i - l];
                        ac += a * b;
                        m += a * a + b * b;
                    }
                    ns[l] = m > 0 ? (float)(2 * ac / m) : 0f;
                    if (ns[l] > max) max = ns[l];
                }
                for (int l = minLag + 1; l < maxLag; l++)
                    if (ns[l] > .86 * max && ns[l] >= ns[l - 1] && ns[l] >= ns[l + 1])
                    {
                        best = ns[l];
                        double d = (double)ns[l - 1] - 2.0 * ns[l] + ns[l + 1];
                        lag = l + (d != 0 ? .5 * ((double)ns[l - 1] - ns[l + 1]) / d : 0);
                        break;
                    }
            }
            bool voiced = best > .55 && rms > gate;
            hist[0] = hist[1];
            hist[1] = hist[2];
            hist[2] = voiced ? r / lag : 0;
            // Syllables: the loudness climbs again after a dip, or the mouth changes shape (the balance between six bands).
            double db = 20 * Math.Log10(rms + 1e-5);
            since++;
            low = db < low ? db : low + .25;
            double[] shape = past[0];
            if (pastCount == past.Length) for (int i = 0; i + 1 < past.Length; i++) past[i] = past[i + 1];
            else shape = past[pastCount++];
            past[pastCount - 1] = shape;
            double avg = 0;
            for (int i = 0; i < 6; i++) { Power[i] = be[i] / hop; shape[i] = 10 * Math.Log10(Power[i] + 1e-9); be[i] = 0; avg += shape[i]; }
            avg /= 6;
            double moved = 0;
            for (int i = 0; i < 6; i++) shape[i] -= avg;
            for (int i = 0; i < 6; i++) moved += Math.Abs(shape[i] - past[0][i]);
            move[0] = move[1];
            move[1] = move[2];
            move[2] = rms > gate ? moved / 6 : 0;
            bool turn = move[1] > 4.2 && move[1] >= move[0] && move[1] > move[2];   // the change has just peaked
            bool onset = false;
            if (rms > gate && ((since > 8 && (db > low + 4.5 || (voiced && !wasVoiced))) || (since > 10 && turn)))
            {
                onset = true;
                since = 0;
                low = db;
            }
            wasVoiced = voiced;
            Level = rms > gate ? rms : 0;
            Pitch = Middle(voiced ? r / lag : 0);
            Voiced = voiced;
            Onset = onset;
        }

        // The middle of the last three pitches when two of them were there; `now` when only this one was.
        double Middle(double now)
        {
            int count = 0;
            double a = 0, b = 0, c = 0;
            foreach (double f in hist)
            {
                if (!(f > 0)) continue;
                if (count == 0) a = f; else if (count == 1) b = f; else c = f;
                count++;
            }
            if (count < 2) return now;
            if (count == 2) return Math.Max(a, b);
            return Math.Max(Math.Min(a, b), Math.Min(Math.Max(a, b), c));
        }
    }

    // The readings against how this person usually speaks: loudness 0..1 of their own loudest, pitch in semitones from their
    // own middle.
    sealed class VoiceFollow
    {
        double last;
        int n = 15, slip;

        public double Loud, Semis, Hz, Peak = .05, Mean = VoiceMath.Log2(185);
        public bool Voiced, Onset;

        public void Take(TalkReading ear)
        {
            Onset = ear.Onset;
            Voiced = ear.Voiced;
            double level = ear.Level;
            if (level > 0)
            {
                Peak = Math.Max(level, Math.Max(Peak * .998, .02));
                Loud = Math.Min(1, level / Peak);
            }
            else Loud = 0;
            double f = ear.Pitch;
            if (f > 0)
            {
                if (last > 0)
                {
                    // An octave slip of the reading, put right for a few of them (then it was the voice after all).
                    double c = Far(f / 2) < Far(f) ? f / 2 : f;
                    c = Far(c) < Far(f * 2) ? c : f * 2;
                    if (c != f && slip++ < 7) f = c; else slip = 0;
                }
                last = last > 0 ? last * Math.Pow(f / last, .55) : f;
                f = last;
                n++;
                Mean += (VoiceMath.Log2(f) - Mean) / Math.Min(n, 300);
                Hz = f;
                Semis = VoiceMath.Clamp(12 * (VoiceMath.Log2(f) - Mean), -10, 14);
            }
            else if (!(level > 0)) last = 0;
        }

        double Far(double f) => Math.Abs(VoiceMath.Log2(f / last));
    }

    // Ready-made syllables of the piece in the rhythm, pitch and loudness of the speaker.
    sealed class BabbleVoice
    {
        struct Note { public SyllableBank.Clip C; public double P, A; public bool Off; public int Fade; }

        readonly double sr, lo, hi, vibRate, vibDepth, vibLate, wet;
        readonly SyllableBank bank;
        readonly VoiceDice dice = new VoiceDice(11);
        readonly EchoRoom room;
        readonly List<Note> notes = new List<Note>(5);
        int syllable = -1, quiet = 99;
        double env, to, hz, want, t, since = 1, lp, loud, dc, dx;

        public double Base;

        public BabbleVoice(double rate, SyllableBank syllables, double home, double low, double high, double[] vib, double roomShare, double size, double back)
        {
            sr = rate; bank = syllables; Base = home; lo = low; hi = high;
            vibRate = vib == null ? 0 : vib[0]; vibDepth = vib == null ? 0 : vib[1]; vibLate = vib == null ? .2 : vib[2];
            wet = roomShare;
            room = new EchoRoom(rate, size, back, .45);
            hz = want = home;
        }

        double Pitch(double semis)
        {
            double h = Base * Math.Pow(2, semis * Follow / 12);
            while (h > hi) h /= 2;
            while (h < lo) h *= 2;
            return h;
        }
        public double Follow = 1;

        void Start(bool same)
        {
            if (!same)
            {
                int k = syllable;
                while (bank.Syllables > 1 && k == syllable) k = (int)Math.Floor(dice.Next() * bank.Syllables);
                syllable = Math.Max(0, k);
                since = 0;
            }
            var best = default(SyllableBank.Clip);
            double near = double.MaxValue;
            foreach (var c in bank.Clips)
            {
                if (c.Syllable != syllable) continue;
                double d = Math.Abs(VoiceMath.Log2(c.Hz / want));
                if (d <= near) { near = d; best = c; }
            }
            for (int i = 0; i < notes.Count; i++) { var g = notes[i]; g.Off = true; notes[i] = g; }
            notes.Add(new Note { C = best, P = same ? best.LoopStart : 0, A = same ? 0 : 1, Fade = Math.Min(best.LoopEnd - best.LoopStart - 1, 300) });
            if (notes.Count > 4) notes.RemoveAt(0);
        }

        bool AllOff()
        {
            foreach (var g in notes) if (!g.Off) return false;
            return true;
        }

        public void Frame(VoiceFollow v)
        {
            bool on = v.Loud > 0;
            quiet = on ? 0 : quiet + 1;
            if (v.Voiced) want = Pitch(v.Semis);
            if (v.Onset && on) { hz = want; Start(false); }
            else if (v.Voiced && quiet == 0 && AllOff()) { hz = want; Start(false); }
            if (notes.Count > 0 && v.Voiced)
            {
                var c = notes[notes.Count - 1];
                double ratio = want / c.C.Hz;
                if (!c.Off && (ratio > 1.5 || ratio < .67))
                {
                    // Another recording of the same syllable is nearer now.
                    int before = notes.Count;
                    Start(true);
                    if (notes[notes.Count - 1].C.Start == c.C.Start)
                    {
                        notes.RemoveAt(notes.Count - 1);
                        if (notes.Count > 0 && notes.Count >= before - 1) { var g = notes[notes.Count - 1]; g.Off = false; notes[notes.Count - 1] = g; }
                    }
                }
            }
            to = on ? Math.Pow(v.Loud, .7) * (v.Voiced ? 1 : .55) : 0;
            loud += (v.Loud - loud) * .25;
            if (quiet > 9) for (int i = 0; i < notes.Count; i++) { var g = notes[i]; g.Off = true; notes[i] = g; }
        }

        double At(int start, double p)
        {
            int i = (int)p;
            double k = p - i;
            float a = bank.Data[start + i], b = bank.Data[start + i + 1];
            return a + (b - a) * k;
        }

        public double Step()
        {
            double dt = 1 / sr;
            t += dt;
            since += dt;
            env += (to - env) * (to > env ? .006 : .0011) * 48000 / sr;
            hz *= 1 + (want / hz - 1) * .0011 * 48000 / sr;
            double vib = vibDepth > 0 ? Math.Pow(2, vibDepth / 12 * Math.Sin(VoiceMath.Tau * vibRate * t) * VoiceMath.Clamp((since - vibLate) / .15, 0, 1)) : 1, y = 0;
            for (int i = 0; i < notes.Count; i++)
            {
                var g = notes[i];
                g.P += hz * vib / g.C.Hz * bank.Rate / sr;
                int loop = g.C.LoopEnd - g.C.LoopStart;
                if (g.P >= g.C.LoopEnd) g.P -= loop;
                double s = At(g.C.Start, g.P), w = (g.P - (g.C.LoopEnd - g.Fade)) / g.Fade;
                if (w > 0) s = s * (1 - w) + At(g.C.Start, g.P - loop) * w;
                g.A = VoiceMath.Clamp(g.A + (g.Off ? -dt / .035 : dt / .02), 0, 1);
                y += s * g.A;
                notes[i] = g;
            }
            if (notes.Count > 0 && notes[0].A == 0 && notes[0].Off) notes.RemoveAt(0);
            y *= env * 1.5;
            lp += (1 - Math.Exp(-VoiceMath.Tau * (2200 + 5200 * loud) / sr)) * (y - lp);
            y = lp;
            y += room.Run(y) * wet;
            double z = y - dx + .996 * dc;
            dx = y;
            dc = z;
            return Math.Tanh(z);
        }
    }

    // The speaker's melody hummed as if into a hood: one tone that follows their pitch and loudness, with a few soft overtones
    // that are always the same. A laugh stays a laugh. (The web trial kept the real voice's tones under 170 Hz here: nine
    // tenths of them were this one tone, and this loud.)
    sealed class HumVoice
    {
        static readonly double[] Mouth = { 480, 1050, 1900 }, Sharp = { 2.2, 3.5, 4.5 }, Share = { .85, .6, .32 };
        readonly double sr, wet;
        readonly SweepFilter[] mouth = new SweepFilter[3];
        readonly SweepFilter cloth;
        readonly EchoRoom room;
        double phase, hz, want = 185, loud, loudTo, gate, to;

        public HumVoice(double rate, double size, double roomShare, double wide, double back)
        {
            sr = rate;
            wet = roomShare;
            for (int i = 0; i < 3; i++) mouth[i] = new SweepFilter(rate, Mouth[i] * size, Sharp[i]);
            cloth = new SweepFilter(rate, 2600 * size, .6);
            room = new EchoRoom(rate, 1.1 * wide, back, .35);
        }

        public void Frame(VoiceFollow v)
        {
            if (v.Voiced) want = v.Hz;
            if (loud < .01) hz = want;
            to = v.Loud > 0 ? 1 : 0;
            loudTo = .58 * Math.Pow(v.Loud, 1.3) * (v.Voiced ? 1 : .65);
        }

        public double Step()
        {
            double u = 48000 / sr;
            hz += (want - hz) * .0015 * u;
            loud += (loudTo - loud) * (loudTo > loud ? .003 : .001) * u;
            phase += hz / sr;
            phase -= Math.Floor(phase);
            double n = Math.Sin(VoiceMath.Tau * phase) * loud, h = n * n * .55 - Math.Abs(n) * n * n * .12 + n * .5;
            double z = n * .55;
            for (int i = 0; i < 3; i++) { mouth[i].Run(h); z += mouth[i].Band * Share[i]; }
            gate += (to - gate) * (to > gate ? .006 : .0006) * u;
            z = cloth.Run(z) * gate * .32;
            z += room.Run(z) * wet;
            return Math.Tanh(z);
        }
    }

    // 감정 옹알이: the babble, and the speaker's own melody hummed under it. Both follow the same pitch, whole octaves apart, so
    // they sound like one voice.
    public sealed class FeelVoice : IPieceVoice
    {
        readonly VoiceFollow follow;
        readonly BabbleVoice babble;
        readonly HumVoice hum;
        readonly double home;

        public FeelVoice(int rate, PieceKind piece, SyllableBank bank)
        {
            follow = new VoiceFollow();
            switch (PieceVoices.Index(piece))
            {
                case 1:
                    babble = new BabbleVoice(rate, bank, home = 225, 120, 620, new[] { 8.5, 1.5, .22 }, .10, 1, .55);
                    hum = new HumVoice(rate, 1.1, .12, 1, .5);
                    break;
                case 2:
                    babble = new BabbleVoice(rate, bank, home = 150, 85, 330, new[] { 4.8, .2, .2 }, .55, 2.4, .8);
                    hum = new HumVoice(rate, 1, .5, 2.2, .8);
                    break;
                case 3:
                    babble = new BabbleVoice(rate, bank, home = 104, 65, 235, null, .22, 1.6, .6);
                    hum = new HumVoice(rate, .72, .3, 1.6, .65);
                    break;
                case 4:
                    babble = new BabbleVoice(rate, bank, home = 350, 200, 900, new[] { 5.6, .55, .16 }, .3, 1.8, .7);
                    hum = new HumVoice(rate, 1.2, .25, 1.7, .7);
                    break;
                case 5:
                    babble = new BabbleVoice(rate, bank, home = 130, 75, 320, null, .2, 1.7, .6);
                    hum = new HumVoice(rate, .85, .2, 1.5, .6);
                    break;
                default:
                    babble = new BabbleVoice(rate, bank, home = 390, 200, 900, null, .10, 1, .55);
                    hum = new HumVoice(rate, 1.3, .12, 1, .5);
                    break;
            }
        }

        public void Hear(TalkReading talk)
        {
            double middle = Math.Pow(2, follow.Mean);
            babble.Base = middle * Math.Pow(2, VoiceMath.Round(VoiceMath.Log2(home / middle)));
            follow.Take(talk);
            babble.Frame(follow);
            hum.Frame(follow);
        }

        public double Step() => Math.Tanh(babble.Step() * .95 + hum.Step() * .42);
    }

    // Things that are struck: a handful of tones that ring out, the board under them, and the click of the touch.
    sealed class KnockKit
    {
        // Tones: times the note, loudness, seconds until 60 dB quieter. Board: the same, in Hz. Click: Hz, loudness, seconds.
        public sealed class Stuff { public double[][] Tones, Board; public double Touch; public double[] Click; }

        static double[] T(double a, double b, double c) => new[] { a, b, c };
        public static readonly Stuff Wood = new Stuff
        {
            Tones = new[] { T(1, 1, .055), T(1.27, .3, .034), T(1.67, .42, .029), T(2.36, .48, .024), T(2.87, .6, .021), T(4.25, .32, .016), T(5.23, .42, .014) },
            Board = new[] { T(118, .6, .11), T(214, .55, .095), T(282, .45, .05), T(420, .55, .09) }, Touch = .33, Click = T(3000, .25, .0035),
        };
        public static readonly Stuff Clack = new Stuff
        {
            Tones = new[] { T(1, 1, .045), T(1.13, .8, .04), T(1.37, .6, .03), T(2.2, .5, .02), T(3.4, .3, .014) },
            Board = new[] { T(420, .3, .05) }, Touch = .2, Click = T(5000, .4, .002),
        };
        public static readonly Stuff Hoof = new Stuff
        {
            Tones = new[] { T(1, 1, .05), T(1.36, .35, .032), T(1.49, .4, .029), T(1.93, .3, .024), T(2.38, .4, .02), T(3.19, .45, .016) },
            Board = new[] { T(180, .6, .08), T(300, .55, .05), T(460, .5, .045) }, Touch = .5, Click = T(1900, 1.0, .001),
        };
        // The chess clock's button, after a long talk.
        public static readonly Stuff Button = new Stuff
        {
            Tones = new[] { T(1, 1, .03), T(1.6, .6, .024), T(2.7, .5, .016) },
            Board = new[] { T(180, .6, .06), T(330, .6, .05) }, Touch = .3, Click = T(3500, .7, .0018),
        };

        struct Later { public long At; public Stuff M; public double F, V, Heavy; }

        const int N = 96;
        readonly double sr;
        readonly VoiceDice dice;
        readonly float[] re = new float[N], im = new float[N], c = new float[N], s = new float[N];
        readonly bool[] on = new bool[N];
        readonly double[] ca = new double[4], cr = new double[4], cl = new double[4], ck = new double[4], ch = new double[4];
        readonly List<Later> waiting = new List<Later>(8);
        int next, click;
        long t;

        public KnockKit(double rate, VoiceDice random)
        {
            sr = rate;
            dice = random;
        }

        // `f`: the note in Hz, `v`: how hard 0..1, `after`: seconds from now, `heavy`: the weight of the board under it.
        public void Hit(Stuff m, double f, double v, double after, double heavy)
        {
            if (after > 0) waiting.Add(new Later { At = t + (long)VoiceMath.Round(after * sr), M = m, F = f, V = v, Heavy = heavy });
            else Go(m, f, v, heavy);
        }

        void Go(Stuff m, double f, double v, double heavy)
        {
            double touch = m.Touch * (1.7 - .95 * v) / 1000, spot = .75 + .5 * dice.Next();
            for (int i = 0; i < m.Tones.Length; i++)
            {
                var a = m.Tones[i];
                Add(f * a[0] * (i > 0 ? 1 + (dice.Next() - .5) * .02 : 1), a[1] * (i > 0 ? spot : 1), a[2], v, touch);
            }
            foreach (var a in m.Board) Add(a[0] * (.97 + .06 * dice.Next()) * (heavy > 1 ? 1 / Math.Sqrt(heavy) : 1), a[1] * heavy, a[2], v, touch);
            click = (click + 1) % 4;
            ca[click] = m.Click[1] * v;
            cr[click] = Math.Exp(-1 / (m.Click[2] * sr));
            ck[click] = 1 - Math.Exp(-VoiceMath.Tau * m.Click[0] * (.6 + .8 * v) / sr);
            cl[click] = ch[click] = 0;
        }

        void Add(double h, double gain, double fall, double v, double touch)
        {
            if (h > sr * .45) return;
            int i = next = (next + 1) % N;
            double r = Math.Exp(-6.9078 / (fall * sr)), w = VoiceMath.Tau * h / sr, u = h * touch, d = 1 - 4 * u * u;
            c[i] = (float)(r * Math.Cos(w));
            s[i] = (float)(r * Math.Sin(w));
            re[i] = (float)(gain * v * (Math.Abs(d) < 1e-3 ? .785 : Math.Abs(Math.Cos(Math.PI * u) / d)));
            im[i] = 0;
            on[i] = true;
        }

        public double Step()
        {
            t++;
            for (int i = 0; i < waiting.Count;)
            {
                var w = waiting[i];
                if (w.At > t) { i++; continue; }
                waiting.RemoveAt(i);
                Go(w.M, w.F, w.V, w.Heavy);
            }
            double y = 0;
            for (int i = 0; i < N; i++)
            {
                if (!on[i]) continue;
                float a = re[i] * c[i] - im[i] * s[i], b = re[i] * s[i] + im[i] * c[i];
                re[i] = a;
                im[i] = b;
                y += b;
                if (a * a + b * b < 1e-9f) on[i] = false;
            }
            for (int i = 0; i < 4; i++)
            {
                if (!(ca[i] > 1e-5)) continue;
                cl[i] += ck[i] * ((dice.Next() * 2 - 1) * ca[i] - cl[i]);
                ch[i] += .03 * (cl[i] - ch[i]);
                y += cl[i] - ch[i];
                ca[i] *= cr[i];
            }
            return y;
        }
    }

    // 체스 톡톡: only knocks on a wooden board, a knock to a syllable and more of them while a word is held. The note moves
    // the way the piece moves on the board: the pawn a step at a time, the knight in hops, the rook over fifths and octaves.
    public sealed class TapVoice : IPieceVoice
    {
        // Five notes to the octave: whatever six of them play together fits.
        static readonly int[] Scale = { 0, 2, 4, 7, 9 };

        sealed class Recipe
        {
            public double Base, Lo, Hi, Hop, Amp = 1, Heavy, Bounce, Set, ClackHz, Clack, Slow, Fast, Slide, Room, Size = 1, Back = .55;
            public double AlsoUp, AlsoAmp, AlsoLate;
            public KnockKit.Stuff Stuff = KnockKit.Wood;
        }

        static double C(double semis) => 261.63 * Math.Pow(2, semis / 12);   // from middle C
        static readonly Recipe[] Recipes =
        {
            new Recipe { Base = C(14), Lo = C(5), Hi = C(27), Heavy = .6, Bounce = .062, Set = 1.7, ClackHz = 1650, Clack = .5, Slow = .19, Fast = .075, Slide = .10, Room = .08 },
            new Recipe { Base = C(10), Lo = C(0), Hi = C(22), Hop = .075, Stuff = KnockKit.Hoof, Heavy = .8, Set = 1.5, ClackHz = 1350, Clack = .45, Slow = .26, Fast = .15, Slide = .10, Room = .08 },
            new Recipe { Base = C(12), Lo = C(2), Hi = C(24), Amp = .95, Heavy = .65, AlsoUp = 1.5, AlsoAmp = .4, AlsoLate = .02, Set = 1.6, ClackHz = 1500, Clack = .45, Slow = .2, Fast = .09, Slide = .42, Room = .26, Size = 2.1, Back = .7 },
            new Recipe { Base = C(5), Lo = C(-5), Hi = C(17), Heavy = 1.25, Set = 1.5, ClackHz = 900, Clack = .7, Slow = .22, Fast = .12, Slide = .16, Room = .12, Size = 1.5 },
            new Recipe { Base = C(19), Lo = C(9), Hi = C(31), Amp = .9, Heavy = .6, AlsoUp = 1.26, AlsoAmp = .7, AlsoLate = .012, Set = 1.6, ClackHz = 1900, Clack = .45, Slow = .18, Fast = .07, Slide = .10, Room = .14, Size = 1.6 },
            new Recipe { Base = C(8), Lo = C(-2), Hi = C(18), Heavy = 1.1, AlsoUp = .5, AlsoAmp = .75, AlsoLate = .055, Set = 1.5, ClackHz = 1050, Clack = .6, Slow = .27, Fast = .15, Slide = .12, Room = .16, Size = 1.7 },
        };

        readonly double sr, tone;
        readonly int piece;
        readonly Recipe r;
        readonly VoiceDice dice = new VoiceDice(7);
        readonly VoiceFollow follow;
        readonly KnockKit kit;
        readonly EchoRoom room;
        readonly SweepFilter top, slide;
        int note, side = 1, quiet = 99, talked;
        bool first = true;
        double since = 9, slideGain, slideTo, dx, dc;

        public TapVoice(int rate, PieceKind kind, double tone)
        {
            sr = rate;
            piece = PieceVoices.Index(kind);
            r = Recipes[piece];
            this.tone = tone * 3;
            follow = new VoiceFollow();
            kit = new KnockKit(rate, dice);
            room = new EchoRoom(rate, r.Size, r.Back, .45);
            top = new SweepFilter(rate, 7000, .6);
            slide = new SweepFilter(rate, 1500, .9);
        }

        static int Floor(double a, int b) => (int)Math.Floor(a / b);
        static double Semis(int step) => 12 * Floor(step, Scale.Length) + Scale[(step % Scale.Length + Scale.Length) % Scale.Length];

        static int Near(double semis)
        {
            int best = 0, n = Scale.Length, o = (int)Math.Floor(semis / 12) * n;
            for (int d = o - 1; d <= o + n; d++) if (Math.Abs(Semis(d) - semis) < Math.Abs(Semis(best) - semis)) best = d;
            return best;
        }

        // The wanted height to the note the piece can move to; the knight's hop goes over another one first.
        int Move(double semis, out int? over)
        {
            int want = Near(semis), at = note;
            over = null;
            switch (piece)
            {
                case 0: want = first ? Math.Max(at - 2, Math.Min(at + 2, want)) : at + Math.Max(-1, Math.Min(1, want - at)); break;
                case 1: side = want > at ? 1 : want < at ? -1 : -side; over = want + 2 * side; break;
                case 3:
                    int n = Scale.Length, fifth = Array.IndexOf(Scale, 7), o = Floor(want, n) * n, k = want - o;
                    want = o + (k < fifth / 2.0 ? 0 : k < (fifth + n) / 2.0 ? fifth : n);
                    break;
                case 5: want = at + Math.Max(-1, Math.Min(1, want - at)); break;
            }
            note = want;
            first = false;
            return want;
        }

        double Hz(double semis)
        {
            double h = r.Base * Math.Pow(2, (semis + tone) / 12);
            while (h > r.Hi) h /= 2;
            while (h < r.Lo) h *= 2;
            return h;
        }

        // One syllable (how = 1), or one more knock while it is held.
        void Say(VoiceFollow v, double how)
        {
            bool start = first;
            double hz = Hz(Semis(Move(v.Semis, out var over))), hard = VoiceMath.Clamp(.25 + .75 * v.Loud, 0, 1) * how, wait = 0;
            if (over != null && r.Hop > 0)
            {
                wait = r.Hop;
                kit.Hit(r.Stuff, Hz(Semis(over.Value)), hard * r.Amp * .7, 0, r.Heavy);
            }
            kit.Hit(r.Stuff, hz, start ? r.Amp : hard * r.Amp, wait, r.Heavy * (start ? r.Set : 1));
            if (how == 1 && .6 * v.Loud + .05 * v.Semis > .62) kit.Hit(KnockKit.Clack, r.ClackHz * (.96 + .08 * dice.Next()), r.Clack, wait + .012, .6);
            if (r.AlsoAmp > 0) kit.Hit(r.Stuff, hz * r.AlsoUp, hard * r.Amp * r.AlsoAmp, wait + r.AlsoLate, 0);
            if (r.Bounce > 0 && how == 1 && v.Loud > .5) kit.Hit(r.Stuff, hz * 1.02, hard * r.Amp * .22, wait + r.Bounce, r.Heavy * .5);
            since = 0;
        }

        void Frame(VoiceFollow v)
        {
            bool on = v.Loud > 0;
            since += .01;
            int was = quiet;
            quiet = on ? 0 : quiet + 1;
            if (on)
            {
                talked++;
                if (was > 55) { first = true; talked = 0; }
                double hot = VoiceMath.Clamp(.55 * v.Loud + .045 * v.Semis, 0, 1), gap = r.Slow + (r.Fast - r.Slow) * hot;
                if (v.Onset && since > .075) Say(v, 1);
                else if (v.Voiced && since > .5 && was > 3) Say(v, 1);
                else if (v.Voiced && since > gap) Say(v, .62);
            }
            if (quiet == 60 && talked > 18)
            {
                kit.Hit(KnockKit.Button, 1000, .5, 0, 1);
                kit.Hit(KnockKit.Button, 700, .34, .07, 1);
            }
            slideTo = on && !v.Voiced ? r.Slide * v.Loud : 0;
        }

        public void Hear(TalkReading talk)
        {
            follow.Take(talk);
            Frame(follow);
        }

        public double Step()
        {
            double y = kit.Step();
            slideGain += (slideTo - slideGain) * .002 * 48000 / sr;
            if (slideGain > 1e-4) { slide.Run((dice.Next() * 2 - 1) * slideGain); y += slide.Band * .5; }
            y = top.Run(y);
            y += room.Run(y) * r.Room;
            double z = y - dx + .997 * dc;
            dx = y;
            dc = z;
            return Math.Tanh(z);
        }
    }
}
