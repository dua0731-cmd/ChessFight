using System;
using System.Collections.Generic;
using System.Threading;

namespace ChessFight.Network
{
    // R1193: my own talk, cut into utterances and read into words by a thread of its own (SpeechReader), for the bubble over my
    // piece. While somebody still talks, what there is so far is read again and again (the words appear as they are said);
    // when they stop, or pause, all of it once more. The game's own thread only hands in sound and takes out words.
    public sealed class SpeechToText : IDisposable
    {
        public struct Saying
        {
            public ushort Number;    // which utterance
            public string Text;      // as recognised, swears and all: SpeechFilter comes before anything leaves this PC
            public bool Last;        // nothing more comes for it
            public bool Shout;
        }

        // Before the voice opened (voice activated): this much of it still belongs to the first word.
        const double Before = .3;
        // This long without talk ends an utterance; so does a pause this long inside one that already has some words.
        const double Quiet = .3, Pause = .65;
        const double Longest = 9;
        // The first reading, and how much more sound another one takes.
        const double First = .45, More = .5;
        // Shouting: this many times as loud as one usually gets (as RMS, 1 the most there is), and never softer than Loud.
        const double Louder = 1.7, Loud = .08, Usually = .16;

        readonly object gate = new object();
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        readonly Queue<Saying> said = new Queue<Saying>();
        readonly string folder, language;
        readonly int threads;
        Thread worker;
        volatile bool closing, ready;
        volatile string problem = "";

        sealed class Utterance
        {
            public ushort Number;
            public float[] Sound = new float[1 << 16];
            public int Count, ReadUpTo;
            public bool Ended, Shout;
        }

        readonly List<Utterance> waiting = new List<Utterance>();   // the last one may still be growing
        Utterance now;
        readonly float[] lead = new float[48000];
        int leadCount, leadAt, rate = 48000;
        ushort number;
        double heardAt = double.NegativeInfinity, loudAt = double.NegativeInfinity;
        // Loudness: how loud this person's utterances usually get, this one so far, and the last piece of it.
        double usual = Usually, top, level;

        public SpeechToText(string folder, string language = "ko", int threads = 2)
        {
            this.folder = folder;
            this.language = language;
            this.threads = threads;
        }

        public bool Ready => ready;
        public string Problem => problem;
        // Words are on their way for what is being said (or were): no "…" is needed.
        public bool Talking => now != null;

        // Reads the model in beforehand, so that the first words are not two seconds late.
        public void Start()
        {
            if (worker != null || closing) return;
            worker = new Thread(Work) { IsBackground = true, Name = "Speech to text", Priority = ThreadPriority.BelowNormal };
            worker.Start();
        }

        // A piece of the microphone's sound (16-bit). `talking`: it goes out to the others.
        public void Hear(byte[] pcm16, int bytes, int sampleRate, float gain, bool talking, double time)
        {
            int n = pcm16 == null ? 0 : Math.Min(bytes, pcm16.Length) / 2;
            if (n <= 0 || worker == null) return;
            if (sampleRate != rate) { End(); rate = sampleRate; leadCount = 0; }
            double sum = 0;
            for (int i = 0; i < n; i++) { double s = (short)(pcm16[2 * i] | pcm16[2 * i + 1] << 8) / 32768.0 * gain; sum += s * s; }
            level = Math.Sqrt(sum / n);
            if (!talking)
            {
                for (int i = 0; i < n; i++)
                {
                    lead[leadAt] = Sample(pcm16, i, gain);
                    leadAt = (leadAt + 1) % lead.Length;
                }
                leadCount = Math.Min(leadCount + n, Math.Min(lead.Length, (int)(Before * rate)));
                return;
            }
            heardAt = time;
            lock (gate)
            {
                if (now == null)
                {
                    now = new Utterance { Number = ++number };
                    waiting.Add(now);
                    top = 0;
                    loudAt = time;
                    for (int i = 0; i < leadCount; i++) Add(now, lead[(leadAt - leadCount + i + lead.Length) % lead.Length]);
                    leadCount = 0;
                }
                for (int i = 0; i < n; i++) Add(now, Sample(pcm16, i, gain));
            }
            top = Math.Max(top, level);
            if (level > Math.Max(.006, top * .12)) loudAt = time;
            now.Shout |= level > Math.Max(Loud, usual * Louder);
            wake.Set();
        }

        static float Sample(byte[] b, int i, float gain)
        {
            float s = (short)(b[2 * i] | b[2 * i + 1] << 8) / 32768f * gain;
            return s > 1f ? 1f : s < -1f ? -1f : s;
        }

        static void Add(Utterance u, float s)
        {
            if (u.Count == u.Sound.Length) Array.Resize(ref u.Sound, u.Count * 2);
            u.Sound[u.Count++] = s;
        }

        // Once a frame: ends what is over.
        public void Tick(double time)
        {
            if (now == null) return;
            double length = (double)now.Count / rate;
            if (time - heardAt > Quiet || length > Longest || (length > 1 && time - loudAt > Pause)) End();
        }

        void End()
        {
            if (now == null) return;
            if (top > .006) usual += (top - usual) * .25;
            lock (gate) now.Ended = true;
            now = null;
            wake.Set();
        }

        public bool Next(out Saying saying)
        {
            lock (gate)
            {
                bool any = said.Count > 0;
                saying = any ? said.Dequeue() : default;
                return any;
            }
        }

        void Work()
        {
            SpeechReader reader = null;
            try
            {
                reader = SpeechReader.Open(folder, language, threads, out string why);
                problem = why;
                ready = reader != null;
                var sound = new float[1 << 16];
                double took = 0;
                while (!closing)
                {
                    Utterance u = null;
                    int count = 0;
                    bool last = false;
                    lock (gate)
                    {
                        // The ended ones first, in their order; the one still growing when it has grown enough.
                        foreach (var w in waiting)
                            if (w.Ended || (w.Count - w.ReadUpTo) / (double)rate >= (w.ReadUpTo == 0 ? First : Math.Max(More, took * 2.5))) { u = w; break; }
                        if (u != null)
                        {
                            count = u.Count;
                            last = u.Ended;
                            u.ReadUpTo = count;
                            if (last) waiting.Remove(u);
                            if (sound.Length < count) sound = new float[u.Sound.Length];
                            Array.Copy(u.Sound, sound, count);
                        }
                    }
                    if (u == null) { wake.WaitOne(200); continue; }
                    string text = "";
                    if (reader != null && count > rate / 5)
                    {
                        var clock = System.Diagnostics.Stopwatch.StartNew();
                        text = reader.Read(sound, count, rate);
                        took = clock.Elapsed.TotalSeconds;
                    }
                    lock (gate) said.Enqueue(new Saying { Number = u.Number, Text = text ?? "", Last = last, Shout = u.Shout });
                }
            }
            catch (Exception e)
            {
                problem = e.GetType().Name + ": " + e.Message;
                ready = false;
            }
            finally { reader?.Dispose(); }
        }

        // The thread frees the library's own memory; the game does not wait for it longer than a moment.
        public void Dispose()
        {
            closing = true;
            wake.Set();
            worker?.Join(1500);
        }
    }
}
