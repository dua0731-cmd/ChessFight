using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;

namespace ChessFight.PawnRush
{
    // What the chapel's courses sound like (R1186 v5, v6; v8, 12-25: water, the doors, the swinging censers): their rules speak of it
    // ("the key that sounds comes down"), an organ that plays by itself without a sound would be read as moving boxes
    // again, and whoever crouches behind a shell hears the next wave rather than sees it. The rest of the chapel has no sounds yet.
    //   the font         (v9) its two walls of water, always; a deep bell as the whirl is about to turn back
    //   the two jars     the stone groaning in its yoke as a full jar begins to tip, then the wave's rush, which runs down the stair
    //                    with its front
    //   the three doors  the water wheel and its ratchet as long as one turns
    //   the keyboards    each has one voice, holding the note of the key that is down: C major from left to right, each keyboard
    //                    an octave over the one below
    //   the trumpets     a blare out of the bell of each that throws
    //   a votive glass   a ring as somebody is thrown off it
    //   the censers      a small bell between two of them each time they draw level, neighbouring pairs a fourth apart: one, two,
    //                    one, two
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

        static AudioClip pipe, ring, chime, groan, wheel, rush, bell;
        static readonly AudioClip[] blares = new AudioClip[RC.TrumpetCount];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            pipe = ring = chime = groan = wheel = rush = bell = null;
            for (int k = 0; k < blares.Length; k++) blares[k] = null;
        }

        ChapelRound round;
        ChapelVotives votives;
        readonly AudioSource[] keyboards = new AudioSource[RC.KeyboardCount];
        readonly long[] note = new long[RC.KeyboardCount];
        readonly AudioSource[] voices = new AudioSource[Voices];
        readonly AudioSource[] waves = new AudioSource[RC.StairCount];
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
            for (int side = 0; side < waves.Length; side++)
            {
                var a = Source("Water wave " + (side + 1), 4f, 24f);
                a.clip = rush != null ? rush : rush = Rush();
                a.loop = true;
                a.volume = 0f;
                a.Play();
                waves[side] = a;
            }
            // The walls of water: in the middle of what of each is over the pool.
            for (int side = 0; side < RC.StairCount; side++)
            {
                var a = Source("Water wall " + (side + 1), 3f, 15f);
                a.clip = rush;
                a.loop = true;
                a.pitch = side == 0 ? .84f : .79f;
                a.volume = Heard(-31f);
                RC.FontPoint(RC.WallA, (RC.WallIn + RC.WaterR) / 2, out double x, out double z);
                a.transform.localPosition = new Vector3((float)(side == 0 ? x : 2 * RC.FontX - x), .6f, (float)z);
                a.Play();
            }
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
            Water(now, seed);
            if (live)
            {
                Whirl(before, now, seed);
                Jars(before, now, seed);
                Doors(now, seed);
                Trumpets(now, seed);
                Censers(before, now, seed);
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

        // A wave's voice goes down its stair with its front, from a moment before the water is on the steps till it is through the grating.
        void Water(double now, int seed)
        {
            double run = (RC.WaveS0 - RC.WaveS1) / RC.WaveSpeed;
            for (int side = 0; side < waves.Length; side++)
            {
                double since = RC.WaveSince(now, seed, side);
                bool runs = since < run || since > RC.WavePeriod - .25;
                if (runs)
                {
                    double s = since < run ? RC.WaveFront(since) : RC.WaveS0;
                    RC.StairPoint(side, s, RC.StairMid, out double x, out double z);
                    waves[side].transform.localPosition = new Vector3((float)x, (float)RC.StairY(RC.StairAngle(s)) + .7f, (float)z);
                }
                float want = runs ? Heard(-24f) : 0f;
                waves[side].volume = Mathf.MoveTowards(waves[side].volume, want, Time.unscaledDeltaTime * Heard(-24f) / (runs ? .25f : .5f));
            }
        }

        // Lower as it is about to run forward, higher as it is about to run back.
        void Whirl(double from, double to, int seed)
        {
            if (RC.WhirlTurns(from, seed, out int way) < RC.WhirlWarn || RC.WhirlTurns(to, seed, out _) >= RC.WhirlWarn) return;
            if (bell == null) bell = Bell();
            Play(bell, new Vector3((float)RC.FontX, (float)RC.BasinTop + 3f, (float)RC.FontZ), -24f, way > 0 ? 1.12f : .94f);
        }

        void Jars(double from, double to, int seed)
        {
            const double Starts = RC.WavePeriod - RC.JarWarn;
            for (int side = 0; side < RC.StairCount; side++)
            {
                if (RC.WaveSince(from, seed, side) >= Starts || RC.WaveSince(to, seed, side) < Starts) continue;
                if (groan == null) groan = Groan();
                RC.FontPoint(RC.JarA, RC.JarR, out double x, out double z);
                Play(groan, new Vector3((float)(side == 0 ? x : 2 * RC.FontX - x), (float)RC.JarAxis, (float)z), -24f, side == 0 ? 1f : .94f);
            }
        }

        void Doors(double now, int seed)
        {
            for (int k = 0; k < RC.DrumCount; k++)
            {
                if (!RC.DrumTurns(now, seed, k) || RC.DrumTurns(before, seed, k)) continue;
                if (wheel == null) wheel = Wheel();
                Play(wheel, new Vector3((float)RC.DrumX[k], (float)RC.LoftY + 2.6f, (float)RC.FacadeZ), -23f, 1f + .06f * (k - 1));
            }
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

        // Every other pair at the same moment, so the nearest one's leads.
        void Censers(double from, double to, int seed)
        {
            for (int k = 0; k + 1 < RC.CenserCount; k++)
            {
                if (RC.MeetNumber(from, seed, k) == RC.MeetNumber(to, seed, k)) continue;
                if (chime == null) chime = Chime();
                RC.CenserAt(to, seed, k, out double d, out double top, out _);
                RC.BridgeFrame.To(d, (RC.CenserMid(k) + RC.CenserMid(k + 1)) * .5, out double x, out double z);
                Play(chime, new Vector3((float)x, (float)top + 1.5f, (float)z), -26f, k % 2 == 0 ? 1f : 4f / 3f);
            }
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

        // A great stone vessel leaning over in its yoke: a low creak in fits, water stirring in it, more and more till it runs over.
        static AudioClip Groan()
        {
            var random = new System.Random(6);
            const int bubbles = 18;
            float length = (float)(RC.JarWarn - RC.JarPours) + .5f, low = 0f;
            float[] at = new float[bubbles], hz = new float[bubbles];
            for (int i = 0; i < bubbles; i++)
            {
                at[i] = (length - .2f) * Mathf.Sqrt((i + (float)random.NextDouble()) / bubbles);
                hz[i] = Mathf.Lerp(420f, 980f, (float)random.NextDouble());
            }
            return Make("ChapelJarGroan", length, false, t =>
            {
                float u = t / length, bite = Mathf.Pow(.5f + .5f * Mathf.Sin(2f * Mathf.PI * (13f * t + 3f * t * t)), 6f), v = 0f;
                low += ((float)(random.NextDouble() * 2.0 - 1.0) - low) * .12f;
                v += bite * (Wave(92f, t) + .6f * Wave(187f, t) + 1.4f * low) * Mathf.Clamp01(t / .06f) * (1f - .45f * u);
                for (int i = 0; i < bubbles; i++)
                {
                    float into = t - at[i];
                    if (into < 0f || into > .12f) continue;
                    v += (.25f + .5f * u) * Mathf.Sin(2f * Mathf.PI * hz[i] * (into + 2.6f * into * into)) * Mathf.Clamp01(into / .006f) * Mathf.Exp(-into / .028f);
                }
                return v;
            });
        }

        // A water wheel that turns a door: a ratchet's wooden clicks, quick in the middle of the turn, water pouring over them.
        static AudioClip Wheel()
        {
            var random = new System.Random(31);
            float length = (float)RC.DrumTurnSeconds + .1f, soft = 0f, deep = 0f;
            const int clicks = 12;
            var at = new float[clicks];
            for (int i = 0; i < clicks; i++)
            {
                // Where the turn (Smooth) has gone this share of its way.
                float want = (i + .5f) / clicks, a = 0f, b = 1f;
                for (int k = 0; k < 20; k++)
                {
                    float mid = (a + b) * .5f;
                    if (RC.Smooth(mid) < want) a = mid;
                    else b = mid;
                }
                at[i] = a * (float)RC.DrumTurnSeconds;
            }
            return Make("ChapelDoorWheel", length, false, t =>
            {
                float white = (float)(random.NextDouble() * 2.0 - 1.0), v = 0f;
                soft += (white - soft) * .35f;
                deep += (soft - deep) * .05f;
                v += (soft - deep) * .55f * Mathf.Clamp01(t / .12f) * Mathf.Clamp01((length - t) / .35f);
                for (int i = 0; i < clicks; i++)
                {
                    float into = t - at[i];
                    if (into < 0f || into > .1f) continue;
                    v += (Wave(i % 2 == 0 ? 310f : 268f, into) * Mathf.Exp(-into / .018f) + .5f * Wave(1240f, into) * Mathf.Exp(-into / .005f)) * 1.1f;
                }
                return v;
            });
        }

        // Clear water running over steps: bright noise with a slow heave in it, two seconds whose end runs into their beginning.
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
                deep += (white - deep) * (.06f + .05f * heave);
                soft += (white - soft) * .45f;
                low += (deep - low) * .012f;                  // what would only rumble
                all[i] = (deep - low) * (1.3f + .6f * heave) + (soft - deep) * (.32f + .22f * heave);
            }
            for (int i = 0; i < over; i++)
            {
                float u = i / (float)over;
                all[i] = all[i] * Mathf.Sqrt(u) + all[length + i] * Mathf.Sqrt(1f - u);
            }
            return Make("ChapelWaterRush", Seconds, true, t => all[Mathf.Min(length - 1, Mathf.RoundToInt(t * Rate))]);
        }

        // A thick glass struck.
        static AudioClip Ring() => Make("ChapelGlassRing", .6f, false, t =>
            Wave(1318f, t) * Mathf.Exp(-t / .16f) + .55f * Wave(3120f, t) * Mathf.Exp(-t / .09f) + .3f * Wave(5480f, t) * Mathf.Exp(-t / .05f)
            + .9f * Wave(330f, t) * Mathf.Exp(-t / .035f));

        // A bell under water: what a font would strike.
        static AudioClip Bell() => Make("ChapelWhirlBell", 1.5f, false, t =>
            (Wave(294f, t) * Mathf.Exp(-t / .55f) + .6f * Wave(294f * 2.4f, t) * Mathf.Exp(-t / .3f) + .25f * Wave(294f * 4.1f, t) * Mathf.Exp(-t / .14f)) * Mathf.Clamp01(t / .006f) * (1f + .12f * Wave(5f, t)));

        // A small silver bell on a censer's chain.
        static AudioClip Chime() => Make("ChapelCenserChime", .8f, false, t =>
            (Wave(880f, t) * Mathf.Exp(-t / .22f) + .5f * Wave(2425f, t) * Mathf.Exp(-t / .12f) + .22f * Wave(4752f, t) * Mathf.Exp(-t / .06f)) * Mathf.Clamp01(t / .004f));
    }
}
