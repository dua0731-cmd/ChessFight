using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;

namespace ChessFight.PawnRush
{
    // What the chapel's courses of 12-24 sound like (R1131 v5, v6): their rules speak of it ("the key that sounds comes down",
    // "at the clack one has to be in the air"), an organ that plays by itself without a sound would be read as moving boxes
    // again, and whoever crouches behind a shell hears the next wave rather than sees it. The rest of the chapel has no sounds yet.
    //   the great candle its wax bubbling up as the brim swells, then the wave's rush, which runs down the stair with its front
    //   the keyboards    each has one voice, holding the note of the key that is down: C major from left to right, each keyboard
    //                    an octave over the one below
    //   the trumpets     a blare out of the bell of each that throws
    //   a votive glass   a ring as somebody is thrown off it
    //   the cradle       two jingles of the chains as the rims begin to blink and half way, then the clack where it strikes: one,
    //                    two, jump
    // Synthesised here, no files: stand-ins until the map has recorded ones. Loudness as PAWN_RUSH_AUDIO.md section 0 asks, worked
    // out, not listened to. Every moment is the shared clock's and the seed's (a glass: what every PC sees touch it), so nothing is
    // sent; every source goes through SectionSoundGate (heard only in here, times the effects volume).
    public sealed class RoyalChapelSound : MonoBehaviour
    {
        const int Rate = 22050, Voices = 10;
        // Clips are made as loud as each other: the loudest BodySeconds of each has this RMS (-15 dB).
        const float Body = .178f, BodySeconds = .3f;
        // The volume a clip of that loudness is heard at `db` with at the default effects volume (.8), close by.
        static float Heard(float db) => Mathf.Min(1f, Mathf.Pow(10f, db / 20f) / (.8f * Body));

        // A clock step longer than this (the first frame, a hitch, joining late) plays no one-off.
        const double LongestStep = .5;

        static readonly int[] Major = { 0, 2, 4, 5, 7, 9, 11, 12 };
        static readonly float[] KeyboardDb = { -25f, -26.5f, -28f };         // high notes carry further
        static readonly int[] Fanfare = { 0, 4, 7, 12, 16, 19 };             // semitones over TrumpetHz

        const float PipeHz = 524f, TrumpetHz = 262f;

        static AudioClip pipe, ring, clack, jingle, boil, rush;
        static readonly AudioClip[] blares = new AudioClip[RC.TrumpetCount];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            pipe = ring = clack = jingle = boil = rush = null;
            for (int k = 0; k < blares.Length; k++) blares[k] = null;
        }

        ChapelRound round;
        ChapelVotives votives;
        readonly AudioSource[] keyboards = new AudioSource[RC.KeyboardCount];
        readonly long[] note = new long[RC.KeyboardCount];
        readonly AudioSource[] voices = new AudioSource[Voices];
        AudioSource wave;
        readonly float[] struck = new float[RC.VotiveCount];
        int nextVoice;
        double before = double.NaN;

        void Start()
        {
            if (Application.isBatchMode) { enabled = false; return; }
            round = GetComponent<ChapelRound>();
            votives = GetComponentInChildren<ChapelVotives>(true);
            for (int i = 0; i < Voices; i++) voices[i] = Source("Chapel sound " + (i + 1), 4f, 32f);
            for (int b = 0; b < keyboards.Length; b++)
            {
                var a = Source("Organ keyboard " + (b + 1), 4f, 26f);
                a.clip = pipe != null ? pipe : pipe = Pipe();
                a.loop = true;
                a.volume = 0f;
                a.Play();
                keyboards[b] = a;
                note[b] = long.MinValue;
            }
            wave = Source("Wax wave", 4f, 26f);
            wave.clip = rush != null ? rush : rush = Rush();
            wave.loop = true;
            wave.volume = 0f;
            wave.Play();
            for (int i = 0; i < struck.Length; i++) struck[i] = float.NegativeInfinity;
        }

        AudioSource Source(string label, float near, float far)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            var a = go.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.spatialBlend = 1f;
            a.rolloffMode = AudioRolloffMode.Linear;
            a.minDistance = near;
            a.maxDistance = far;
            a.dopplerLevel = 0f;
            SectionSoundGate.Gate(a);
            return a;
        }

        // Played in Update, so the gate (its LateUpdate) has each voice's place the same frame.
        void Update()
        {
            double now = ObstacleClock.Now, step = now - before;
            bool live = step > 0 && step < LongestStep;
            int seed = round != null ? round.Seed : 1;
            Keyboards(now, seed);
            Wax(now, seed);
            if (live)
            {
                Boil(before, now, seed);
                Trumpets(now, seed);
                Cradle(before, now, seed);
            }
            Glasses(live);
            if (double.IsNaN(before) || step != 0) before = now;
        }

        // A keyboard's voice moves to the key that goes down, takes its pitch and holds it as long as the key is down.
        void Keyboards(double now, int seed)
        {
            for (int b = 0; b < keyboards.Length; b++)
            {
                long n = RC.KeyNote(now, seed, b, out double into);
                int key = RC.TuneKey(seed, b, n);
                var a = keyboards[b];
                bool sounds = into >= RC.KeySink * .5 && into <= RC.KeyBeat(b) - .06;
                if (sounds && note[b] != n && a.volume < .02f)
                {
                    note[b] = n;
                    RC.OrganFrame.To(RC.KeyX(key), RC.KeyOn(b), out double x, out double z);
                    a.transform.localPosition = new Vector3((float)x, (float)RC.KeyRestY(b) + .5f, (float)z);
                    a.pitch = Mathf.Pow(2f, (Major[key] + 12 * (b - 2)) / 12f);
                }
                float want = sounds && note[b] == n ? Heard(KeyboardDb[b]) : 0f;
                a.volume = Mathf.MoveTowards(a.volume, want, Time.unscaledDeltaTime / (want > a.volume ? .05f : .07f));
            }
        }

        // The wave's voice goes down the stair with its front, from a moment before the wax is on the steps till it is through the grating.
        void Wax(double now, int seed)
        {
            double since = RC.WaveSince(now, seed), run = (RC.WaveS0 - RC.WaveS1) / RC.WaveSpeed;
            bool runs = since < run || since > RC.WavePeriod - .25;
            if (runs)
            {
                double s = since < run ? RC.WaveFront(since) : RC.WaveS0, a = RC.StairAngle(s);
                RC.FontPoint(a, RC.StairMid, out double x, out double z);
                wave.transform.localPosition = new Vector3((float)x, (float)RC.StairY(a) + .7f, (float)z);
            }
            float want = runs ? Heard(-24f) : 0f;
            wave.volume = Mathf.MoveTowards(wave.volume, want, Time.unscaledDeltaTime * Heard(-24f) / (runs ? .25f : .5f));
        }

        void Boil(double from, double to, int seed)
        {
            const double Starts = RC.WavePeriod - RC.BoilWarn;
            if (RC.WaveSince(from, seed) >= Starts || RC.WaveSince(to, seed) < Starts) return;
            if (boil == null) boil = Bubbling();
            RC.FontPoint(RC.CandleA, RC.CandleR, out double x, out double z);
            Play(boil, new Vector3((float)x, (float)RC.CandleTop, (float)z), -24f, 1f);
        }

        void Trumpets(double now, int seed)
        {
            for (int k = 0; k < RC.TrumpetCount; k++)
            {
                if (!RC.TrumpetBlares(now, seed, k) || RC.TrumpetBlares(before, seed, k) && RC.TrumpetBeat(before, seed) == RC.TrumpetBeat(now, seed)) continue;
                if (blares[k] == null) blares[k] = Blare(k);
                Play(blares[k], new Vector3((float)RC.TrumpetEnd(k), (float)RC.TrumpetTop(k), (float)RC.TrumpetZ(k)), -23f, 1f);
            }
        }

        void Cradle(double from, double to, int seed)
        {
            // The blow whose clack, or whose jingles before it, lie in this step.
            if (RC.BlowNumber(from, seed) != RC.BlowNumber(to, seed))
            {
                if (clack == null) clack = Clack();
                Play(clack, OnBridge(RC.BlowAt(RC.BlowEnd(RC.BlowNumber(to, seed)))), -17f, 1f);
                return;
            }
            double until0 = RC.BlowUntil(from, seed), until1 = RC.BlowUntil(to, seed);
            for (int i = 0; i < 2; i++)
            {
                double mark = RC.BlowWarn * (i == 0 ? 1 : .5);
                if (until0 <= mark || until1 > mark) continue;
                if (jingle == null) jingle = Jingle();
                Play(jingle, OnBridge(RC.BridgeRun * .5), -23f, i == 0 ? .94f : 1.06f);
            }
        }

        static Vector3 OnBridge(double s)
        {
            RC.BridgeFrame.To(0, s, out double x, out double z);
            return new Vector3((float)x, (float)RC.GalleryY + 1f, (float)z);
        }

        void Glasses(bool live)
        {
            if (votives == null) return;
            for (int i = 0; i < struck.Length; i++)
            {
                float at = votives.StruckAt(i);
                if (at <= struck[i]) continue;
                bool first = float.IsNegativeInfinity(struck[i]);
                struck[i] = at;
                if (first || !live) continue;
                if (ring == null) ring = Ring();
                Play(ring, transform.InverseTransformPoint(votives.Foot(i)) + Vector3.up, -22f, .9f + .05f * (i % 5));
            }
        }

        // A one-off in the section's frame.
        void Play(AudioClip clip, Vector3 at, float db, float pitch)
        {
            var a = voices[nextVoice];
            nextVoice = (nextVoice + 1) % Voices;
            a.transform.localPosition = at;
            a.pitch = pitch * Random.Range(.985f, 1.015f);
            a.volume = 1f;
            a.PlayOneShot(clip, Heard(db));
        }

        // ------------------------------------------------------------------ the clips

        delegate float Tone(float t);

        static AudioClip Make(string name, float seconds, bool loops, Tone tone)
        {
            int length = Mathf.RoundToInt(seconds * Rate), body = Mathf.Min(length, Mathf.RoundToInt(BodySeconds * Rate));
            var data = new float[length];
            for (int i = 0; i < length; i++) data[i] = tone((float)i / Rate);
            if (!loops)
                for (int i = 1; i <= 64 && i <= length; i++) data[length - i] *= (i - 1) / 64f;
            double sum = 0, most = 1e-9;
            for (int i = 0; i < length; i++)
            {
                sum += data[i] * data[i];
                if (i >= body) sum -= data[i - body] * data[i - body];
                if (sum > most) most = sum;
            }
            float up = Body / Mathf.Sqrt((float)(most / body));
            for (int i = 0; i < length; i++)
            {
                // What the loudness pushes over the top is bent, not cut.
                float v = data[i] * up;
                data[i] = Mathf.Abs(v) < .7f ? v : Mathf.Sign(v) * (.7f + .28f * (float)System.Math.Tanh((Mathf.Abs(v) - .7f) / .28f));
            }
            var clip = AudioClip.Create(name, length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float Wave(float hz, float t) => Mathf.Sin(2f * Mathf.PI * ((hz * t) % 1f));

        // An organ's open pipe: a full tone, and a second rank a beat a second apart from it. A second of whole waves: it loops.
        static AudioClip Pipe() => Make("ChapelOrganPipe", 1f, true, t =>
        {
            float v = 0f;
            for (int n = 1; n <= 6; n++) v += (Wave(PipeHz * n, t) + .6f * Wave((PipeHz + 1f) * n, t + .13f)) / (n * n * .7f + .3f);
            return v;
        });

        // A reed: many overtones, brighter as it opens.
        static AudioClip Blare(int k)
        {
            float hz = TrumpetHz * Mathf.Pow(2f, Fanfare[k] / 12f);
            return Make("ChapelTrumpet" + k, (float)RC.TrumpetBlast + .12f, false, t =>
            {
                float open = Mathf.Clamp01(t / .05f), close = Mathf.Clamp01(((float)RC.TrumpetBlast + .1f - t) / .12f), v = 0f;
                float at = hz * (1f - .03f * Mathf.Exp(-t / .03f));
                for (int n = 1; n <= 9 && hz * n < Rate * .45f; n++) v += Wave(at * n, t) * Mathf.Pow(.62f + .2f * open, n - 1);
                return v * open * close;
            });
        }

        // A cauldron coming to the boil: bubbles, each a short rising note, more and more of them till the wax runs over.
        static AudioClip Bubbling()
        {
            var random = new System.Random(6);
            const int bubbles = 26;
            float length = (float)(RC.BoilWarn - RC.BoilOver) + .5f;
            float[] at = new float[bubbles], hz = new float[bubbles], loud = new float[bubbles];
            for (int i = 0; i < bubbles; i++)
            {
                at[i] = (length - .2f) * Mathf.Sqrt((i + (float)random.NextDouble()) / bubbles);
                hz[i] = Mathf.Lerp(170f, 520f, (float)random.NextDouble());
                loud[i] = Mathf.Lerp(.45f, 1f, (float)random.NextDouble()) * (.5f + .5f * at[i] / length);
            }
            return Make("ChapelWaxBoil", length, false, t =>
            {
                float v = 0f;
                for (int i = 0; i < bubbles; i++)
                {
                    float into = t - at[i];
                    if (into < 0f || into > .14f) continue;
                    v += loud[i] * Mathf.Sin(2f * Mathf.PI * hz[i] * (into + 3.2f * into * into)) * Mathf.Clamp01(into / .008f) * Mathf.Exp(-into / .035f);
                }
                return v;
            });
        }

        // Thick wax running over steps: deep noise with a slow heave in it, two seconds whose end runs into their beginning.
        static AudioClip Rush()
        {
            const float Seconds = 2f, Over = .3f;
            var random = new System.Random(17);
            int length = Mathf.RoundToInt(Seconds * Rate), over = Mathf.RoundToInt(Over * Rate);
            var all = new float[length + over];
            float deep = 0f, soft = 0f, low = 0f;
            for (int i = 0; i < all.Length; i++)
            {
                float white = (float)(random.NextDouble() * 2.0 - 1.0), heave = .5f + .5f * Mathf.Sin(2f * Mathf.PI * (3f / Seconds) * i / Rate);
                deep += (white - deep) * (.035f + .03f * heave);
                soft += (white - soft) * .22f;
                low += (deep - low) * .004f;                  // what would only rumble
                all[i] = (deep - low) * (2.2f + .9f * heave) + soft * .22f;
            }
            for (int i = 0; i < over; i++)
            {
                float u = i / (float)over;
                all[i] = all[i] * Mathf.Sqrt(u) + all[length + i] * Mathf.Sqrt(1f - u);
            }
            return Make("ChapelWaxRush", Seconds, true, t => all[Mathf.Min(length - 1, Mathf.RoundToInt(t * Rate))]);
        }

        // A thick glass struck.
        static AudioClip Ring() => Make("ChapelGlassRing", .6f, false, t =>
            Wave(1318f, t) * Mathf.Exp(-t / .16f) + .55f * Wave(3120f, t) * Mathf.Exp(-t / .09f) + .3f * Wave(5480f, t) * Mathf.Exp(-t / .05f)
            + .9f * Wave(330f, t) * Mathf.Exp(-t / .035f));

        // Two great silver bowls knock together.
        static AudioClip Clack()
        {
            var random = new System.Random(24);
            return Make("ChapelCenserClack", .9f, false, t =>
                1.6f * (float)(random.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t / .006f)
                + 1.2f * Wave(196f, t) * Mathf.Exp(-t / .07f) + .8f * Wave(523f, t) * Mathf.Exp(-t / .2f)
                + .6f * Wave(871f, t) * Mathf.Exp(-t / .24f) + .4f * Wave(1447f, t) * Mathf.Exp(-t / .15f) + .25f * Wave(2390f, t) * Mathf.Exp(-t / .08f));
        }

        // Its chains: a handful of small links.
        static AudioClip Jingle()
        {
            var at = new[] { 0f, .035f, .06f, .1f, .15f };
            var hz = new[] { 3140f, 4210f, 3620f, 4870f, 3390f };
            return Make("ChapelChainJingle", .32f, false, t =>
            {
                float v = 0f;
                for (int i = 0; i < at.Length; i++)
                    if (t >= at[i]) v += Wave(hz[i], t - at[i]) * Mathf.Exp(-(t - at[i]) / .03f) * (1f - .12f * i);
                return v;
            });
        }
    }
}
