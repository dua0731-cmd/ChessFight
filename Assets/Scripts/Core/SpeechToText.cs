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
            public string Text;      // as recognised, swears and all: SpeechFilter.Cover comes before anything leaves this PC
            public Cry Cry;          // there was no word in it: what to show where Text is empty
            public bool Last;        // nothing more comes for it
            public bool Shout;
            // Of one that is over and gave nothing to show: how long it was, and how much of it had a tone, in seconds. With a
            // tone it is somebody who was not understood; without one the talk key was held down in silence, or it was a noise.
            public float Seconds, Tone;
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
            public float[] Sound;
            public int Rate, Count, ReadUpTo;
            public bool Ended, Shout;
            public Cry Cry;   // what it was taken for at the last reading
        }

        readonly List<Utterance> waiting = new List<Utterance>();   // the last one may still be growing
        // Samples are only ever added to an utterance, so what there is of it is read where it lies. When it is over its room
        // (2 MB, enough for the longest) is the next one's: talk leaves nothing for the garbage collector.
        const int Room = 1 << 19;
        readonly Stack<float[]> rooms = new Stack<float[]>();
        Utterance now;
        readonly float[] lead = new float[48000];
        int leadCount, leadAt, rate = 48000;
        double leadTime;
        ushort number;
        double heardAt = double.NegativeInfinity, loudAt = double.NegativeInfinity;
        // Loudness: how loud this person's utterances usually get, this one so far, and the last piece of it.
        double usual = Usually, top, level;

        // `threads` 0: two where there are processors to spare, else one. The library's second thread runs beside the game's own
        // and not after them as this class's does; with one the words come a tenth of a second later.
        public SpeechToText(string folder, string language = "ko", int threads = 0)
        {
            this.folder = folder;
            this.language = language;
            this.threads = threads > 0 ? threads : Environment.ProcessorCount >= 8 ? 2 : 1;
            rooms.Push(new float[Room]);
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
            if (n <= 0 || worker == null || problem != "") return;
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
                leadTime = time;
                return;
            }
            heardAt = time;
            lock (gate)
            {
                if (now == null)
                {
                    now = new Utterance { Number = ++number, Rate = rate, Sound = rooms.Count > 0 ? rooms.Pop() : new float[Room] };
                    waiting.Add(now);
                    top = 0;
                    loudAt = time;
                    // From before a change to push to talk: long past.
                    if (time - leadTime > Before) leadCount = 0;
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
                reader = SpeechReader.Open(folder, language == "none" ? "auto" : language, threads, out string why);
                problem = why;
                ready = reader != null;
                double took = 0;
                while (reader != null && !closing)
                {
                    Utterance u = null;
                    float[] sound = null;
                    int count = 0;
                    bool last = false;
                    lock (gate)
                    {
                        // The ended ones first, in their order; the one still growing when it has grown enough.
                        foreach (var w in waiting)
                            if (w.Ended || (w.Count - w.ReadUpTo) / (double)w.Rate >= (w.ReadUpTo == 0 ? First : Math.Max(More, took * 2.5))) { u = w; break; }
                        if (u != null)
                        {
                            sound = u.Sound;
                            count = u.Count;
                            last = u.Ended;
                            u.ReadUpTo = count;
                            if (last) waiting.Remove(u);
                        }
                    }
                    if (u == null) { wake.WaitOne(200); continue; }
                    string text = "";
                    if (count > u.Rate / 5)
                    {
                        var clock = System.Diagnostics.Stopwatch.StartNew();
                        string wrote = reader.Read(sound, count, u.Rate, out string heard);
                        text = TalkCry.Shown(wrote, heard, language, sound, count, u.Rate, u.Shout, last, ref u.Cry);
                        took = clock.Elapsed.TotalSeconds;
                    }
                    var saying = new Saying { Number = u.Number, Text = text, Cry = u.Cry, Last = last, Shout = u.Shout };
                    if (last && text == "" && u.Cry == Cry.None)
                    {
                        saying.Seconds = (float)count / u.Rate;
                        saying.Tone = TalkCry.Tone(sound, count, u.Rate);
                    }
                    lock (gate)
                    {
                        said.Enqueue(saying);
                        if (last) rooms.Push(u.Sound);
                    }
                }
            }
            catch (Exception e)
            {
                problem = e.GetType().Name + ": " + e.Message;
                ready = false;
            }
            finally { reader?.Dispose(); }
        }

        // Nothing more is read; the thread frees the library's own memory.
        public void Close()
        {
            closing = true;
            wake.Set();
        }

        // The same, when the game ends: it does not wait for the thread longer than a moment.
        public void Dispose()
        {
            Close();
            worker?.Join(1500);
        }
    }

    // Talk without words: much of what people do in this game, and the recogniser writes nothing for it, or one stray syllable.
    public enum Cry : byte { None, Laugh, Scream }

    // Told by how it goes: a scream is one long high tone, a laugh a row of short ones, a click or a hiss has no tone at all.
    // The numbers lie between actors' laughs and screams (voices of three free games) on one side, and their other lines,
    // sentences, sighs, breath and a thousand noises on the other (UI.md 16-1).
    public static class TalkCry
    {
        // A scream: the seconds its tone lasts, longer where a syllable was recognised in it; its pitch in Hz (men speak at 100
        // to 150, women at 180 to 250), unless it is loud.
        const double Holds = .5, HoldsOver = .8, High = 250;
        // How much of it lies over 1 kHz, against what lies between 600 and 1100 Hz: an open mouth has its loudest tone there.
        const double Wide = .3;
        // The share of a tone that may stand quite still. That of music, bells and engines does; no throat holds a pitch so well.
        const double Still = .75;
        // A laugh: this many peaks in a row, so many seconds apart, the loudness down to this share between them. Laughter of one
        // breath goes on in a tone as long as a scream's and is told from it by shallower dips.
        const int Peaks = 4;
        const double Nearest = .1, Farthest = .28, Dip = .35, Shallow = .45;
        // The first second of a sentence can go like a laugh: before this much of it, only one that is over is taken for one.
        const double Sure = 1.3;
        // No word is without a vowel, and no vowel is shorter than this.
        const double Vowel = .05;

        // One reading of an utterance as it is shown: words, a word drawn out, or "" (then `cry` says what else there is to
        // show). `wrote` and `heard`: the recogniser's text and its own name for the sound. `cry`: what the utterance was
        // taken for at the last reading, and now is.
        public static string Shown(string wrote, string heard, string language, float[] sound, int count, int rate, bool loud, bool last, ref Cry cry)
        {
            string text = SpeechFilter.Tidy(wrote, language), plain = SpeechFilter.Tidy(wrote);
            // Words; or those of a language the game does not listen for, which are nothing to show and no cry either.
            if (!SpeechFilter.Stray(text) || (text == "" && !SpeechFilter.Stray(plain)))
            {
                cry = Cry.None;
                return text;
            }
            var now = Of(sound, count, rate, heard, loud, plain, text != "", last, out bool tone);
            if (now != Cry.None) cry = now;   // it stays one until there are words
            return cry == Cry.Scream ? SpeechFilter.Drawn(text) : cry == Cry.None && tone ? text : "";
        }

        // `loud`: louder than this person usually is. `scrap`: the stray syllable that was written, in whatever language; `word`:
        // it can be shown. `last`: nothing more comes. `tone`: somebody may have said it.
        public static Cry Of(float[] sound, int count, int rate, string heard, bool loud, string scrap, bool word, bool last, out bool tone)
        {
            tone = false;
            if (heard != "" && heard != "Speech" && heard != "Laughter") return Cry.None;   // breath, a cough, music
            var ear = new PieceEar(rate);
            var level = new List<float>();
            var pitch = new List<float>();   // 0 where there is no tone
            double top = 0, low = 0, middle = 0, high = 0;
            for (int i = 0; i < count; i++)
            {
                if (!ear.Feed(sound[i])) continue;
                level.Add((float)ear.Level);
                pitch.Add(ear.Voiced ? (float)ear.Pitch : 0f);
                top = Math.Max(top, ear.Level);
                if (!ear.Voiced) continue;
                low += ear.Power[0] + ear.Power[1];
                middle += ear.Power[2];
                high += ear.Power[3] + ear.Power[4] + ear.Power[5];
            }
            // Readings of 10 ms. A tone may break off for five of them.
            int run = 0, gap = 0, longest = 0, steps = 0, still = 0;
            var tones = new List<float>();
            for (int i = 0; i < level.Count; i++)
            {
                if (level[i] > top * .12 && pitch[i] > 0)
                {
                    tones.Add(pitch[i]);
                    run += 1 + gap;
                    gap = 0;
                    longest = Math.Max(longest, run);
                    if (i == 0 || pitch[i - 1] <= 0) continue;
                    steps++;
                    if (Math.Abs(pitch[i] / pitch[i - 1] - 1) < .003) still++;
                }
                else if (run > 0 && ++gap > 5) run = gap = 0;
            }
            tone = longest >= Vowel * 100;
            int laughs = SpeechFilter.Laughs(scrap);
            bool laughter = heard == "Laughter" || laughs > 2;
            if (!tone || still > steps * Still) return laughter ? Cry.Laugh : Cry.None;
            tones.Sort();
            // Whoever cries out opens the mouth wide: much of it lies over 1 kHz, where instruments and animals have little.
            bool screamed = longest >= (word ? HoldsOver : Holds) * 100 && (tones[tones.Count / 2] >= High || loud) &&
                            high > low && high > middle * Wide;
            int row = Row(level, pitch, top, screamed || laughter ? Shallow : Dip);
            if (laughter) return screamed && row < 2 ? Cry.Scream : Cry.Laugh;
            // Four syllables that were read as such ("어 어 어 어") are no laugh.
            bool may = laughs > 0 || SpeechFilter.Scrap(scrap);
            if (may && row >= (laughs > 0 ? Peaks - 1 : Peaks) && (last || screamed || count > Sure * rate)) return Cry.Laugh;
            return screamed ? Cry.Scream : Cry.None;
        }

        // How many seconds of it have a tone, as a voice has.
        public static float Tone(float[] sound, int count, int rate)
        {
            var ear = new PieceEar(rate);
            int voiced = 0;
            for (int i = 0; i < count; i++) if (ear.Feed(sound[i]) && ear.Voiced) voiced++;
            return voiced * .01f;
        }

        // The longest row of peaks that hold a tone and follow each other as those of a laugh do.
        static int Row(List<float> level, List<float> pitch, double top, double to)
        {
            int row = 0, best = 0, tones = 0, at = 0, before = 0;
            double peak = 0, dip = 0;
            bool rising = true;
            for (int i = 0; i <= level.Count; i++)
            {
                double l = i < level.Count ? level[i] : 0;
                if (l > top * .12 && pitch[i] > 0) tones++;
                if (!rising)
                {
                    if (l < dip) dip = l;
                    else if (l > Math.Max(dip / to, top * .12)) { rising = true; peak = l; at = i; }
                }
                else if (l > peak) { peak = l; at = i; }
                else if (l < peak * to)
                {
                    if (peak > top * .18)
                    {
                        bool follows = row > 0 && at - before >= Nearest * 100 && at - before <= Farthest * 100;
                        row = tones < 3 ? 0 : follows ? row + 1 : 1;
                        best = Math.Max(best, row);
                        before = at;
                    }
                    rising = false;
                    dip = l;
                    tones = 0;
                }
            }
            return best;
        }
    }
}
