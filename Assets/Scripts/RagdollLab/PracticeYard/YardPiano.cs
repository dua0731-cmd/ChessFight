using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using L = ChessFight.RagdollLab.PracticeYardLayout;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The practice yard's big keyboard (R890, user 11-28: "발로 치는 큰 건반 … 플레이어들이 재미를 느끼고 나중에 이게
    /// 유튜브 숏츠나 틱톡 이런 걸로 … 구현해", "특히 소리 부분에 있어서 신경 써"): a piano's keys lying on the yard's
    /// floor, two octaves (C3 - C5: 15 white keys, 10 black), played with the whole body.
    ///   A pawn that steps onto a key, lands on it or slides over it sounds it - louder the harder it comes down; so does a
    /// snowball that hits one, and a big one rolled over them (R1159 ②). The
    ///   key lights up in its note's colour, sinks a little, and throws up a few sparks. Any pawn plays: the player,
    ///   the practice bots that wander on, a bot dropped from an eagle. (The player's clones play from their recording,
    ///   not from where they stand: YardClones.)
    ///   Three gold pads in front of it (one, two, three studs) each start a tune to follow: the next key to step on
    ///   glows; the right key moves on, a wrong one is counted. The same key twice running: jump on the spot.
    ///   Tunes long out of copyright: Twinkle Twinkle Little Star, the Ode to Joy, Frère Jacques.
    /// The sound: PianoSynth's notes (made in code as the yard opens, on another thread), played from a pool of voices
    /// - each note's own place left to right in the stereo field (low notes left), softer steps a little darker (a
    /// low-pass by how hard), and to the sample when a clone's recording plays (PlayScheduled). Low notes are to the
    /// left of someone standing in front of the keys looking at them, as at a piano. It lies on the east floor behind
    /// the training walls, its front to the yard (PracticeYardLayout.PianoPlace / PianoYaw).
    /// </summary>
    public sealed class YardPiano : MonoBehaviour
    {
        const int Voices = 20;
        const float Master = 0.85f, Retrigger = 0.09f, OnHeight = 0.62f;
        static readonly int[] WhiteStep = { 0, 2, 4, 5, 7, 9, 11 };
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        // The tunes: keys by semitone from the lowest (C3 = 0, C4 = 12, G4 = 19 ...).
        static readonly string[] SongNames = { "작은 별", "환희의 송가", "프레르 자크" };
        static readonly int[][] Songs =
        {
            new[] { 12, 12, 19, 19, 21, 21, 19, 17, 17, 16, 16, 14, 14, 12 },
            new[] { 16, 16, 17, 19, 19, 17, 16, 14, 12, 12, 14, 16, 16, 14, 14 },
            new[] { 12, 14, 16, 12, 12, 14, 16, 12, 16, 17, 19, 16, 17, 19 },
        };

        sealed class Step { public int key = -1; public bool on; public float at = -10f; }
        struct Flash { public double at; public int key; public Color color; }

        PracticeYardCourse course;
        readonly Renderer[] keys = new Renderer[PianoSynth.Keys];
        readonly Vector3[] keyAt = new Vector3[PianoSynth.Keys];
        readonly bool[] black = new bool[PianoSynth.Keys];
        readonly float[] lit = new float[PianoSynth.Keys];
        readonly Color[] litColor = new Color[PianoSynth.Keys];
        readonly Dictionary<RagdollPawn, Step> steps = new Dictionary<RagdollPawn, Step>();
        readonly HashSet<RagdollPawn> ignored = new HashSet<RagdollPawn>();
        readonly List<Flash> flashes = new List<Flash>();
        readonly List<Material> made = new List<Material>();
        readonly Renderer[] pads = new Renderer[3];
        MaterialPropertyBlock block;
        Material whiteLook, blackLook, padOff, padOn, sparkLook;
        Texture2D sparkDot;
        ParticleSystem sparks;
        Task<float[][]> making;
        AudioClip[] notes;
        AudioClip tickFirst, tick;
        AudioSource[] voices;
        AudioLowPassFilter[] filters;
        double[] voiceUntil;
        int song = -1, songAt, wrong;
        float songIdleAt, padToldAt = -100f;
        bool grabWas, shown;

        /// <summary>A pawn sounded a key by stepping on it: the pawn, the key (0 .. 24 by semitone from C3), how hard (0 .. 1).</summary>
        public event Action<RagdollPawn, int, float> Played;
        /// <summary>The notes are made and can be heard.</summary>
        public bool Ready => notes != null;
        /// <summary>Notes sounded since the yard opened, the last key, the tune being followed (-1 none) and how far,
        /// tunes finished (for the check).</summary>
        public int NotesPlayed { get; private set; }
        public int LastKey { get; private set; } = -1;
        public int Song => song;
        public int SongAt => songAt;
        public int SongsDone { get; private set; }
        /// <summary>The loop's recording is being made or counted in: the card is YardClones' meanwhile.</summary>
        public bool CardTaken;

        public void Setup(PracticeYardCourse owner)
        {
            course = owner;
            block = new MaterialPropertyBlock();
            whiteLook = Made(new Color(.96f, .94f, .88f), .7f);
            blackLook = Made(new Color(.1f, .09f, .11f), .75f);
            LitMaterials.SetEmission(whiteLook, Color.black);
            LitMaterials.SetEmission(blackLook, Color.black);
            padOff = Made(new Color(.55f, .5f, .45f), .4f);
            padOn = Made(new Color(1f, .8f, .25f), .6f);
            LitMaterials.SetEmission(padOn, new Color(.6f, .4f, .05f));
            var frame = Made(new Color(.3f, .19f, .13f), .5f);
            // The case under and round the keys, then the keys (drawn only: the yard's floor is what is stood on).
            float wide = L.PianoKeyWidth * 15f, deep = L.PianoFrontZ - L.PianoBackZ;
            Vector3 middle = new Vector3(L.PianoEastX - wide * 0.5f, 0f, (L.PianoFrontZ + L.PianoBackZ) * 0.5f);
            Shape("Case", PrimitiveType.Cube, middle + Vector3.up * 0.004f, new Vector3(wide + 0.5f, 0.008f, deep + 0.5f), frame);
            for (int w = 0; w < 15; w++)
            {
                int key = WhiteKey(w);
                keyAt[key] = new Vector3(L.PianoEastX - L.PianoKeyWidth * (w + 0.5f), 0.012f, middle.z);
                keys[key] = Shape("Key " + Name(key), PrimitiveType.Cube, keyAt[key], new Vector3(L.PianoKeyWidth - 0.05f, 0.016f, deep), whiteLook);
                int step = WhiteStep[w % 7];
                if (w == 14 || step == 4 || step == 11) continue;   // no black key after E and B (nor past the top C)
                int sharp = key + 1;
                black[sharp] = true;
                keyAt[sharp] = new Vector3(L.PianoEastX - L.PianoKeyWidth * (w + 1), 0.05f, (L.PianoBlackFrontZ + L.PianoBackZ) * 0.5f);
                keys[sharp] = Shape("Key " + Name(sharp), PrimitiveType.Cube, keyAt[sharp], new Vector3(L.PianoBlackWidth, 0.09f, L.PianoBlackFrontZ - L.PianoBackZ), blackLook);
            }
            // The tunes' pads in front (north) of the keys.
            // R893: the Blender pads (YardPadTune1..3: a brass rim and one, two, three brass eighth notes, read
            // standing on the pad facing the keys); the face is the code's to light. Plain shapes if missing.
            for (int i = 0; i < 3; i++)
            {
                var model = YardModels.Make(YardModels.Props + "YardPadTune" + (i + 1), transform, ToWorld(PadLocal(i)), L.PianoYaw + 180f, 1f,
                                            (r, key) => r.StartsWith("Face", System.StringComparison.Ordinal) ? padOff : null);
                pads[i] = YardModels.Part(model, "Face");
                if (pads[i] != null) { model.name = "Tune pad " + (i + 1); continue; }
                if (model != null) Destroy(model.gameObject);
                pads[i] = Shape("Tune pad " + (i + 1), PrimitiveType.Cylinder, PadLocal(i) + Vector3.up * 0.015f,
                                new Vector3(L.ChessPadRadius * 2f, 0.015f, L.ChessPadRadius * 2f), padOff);
                for (int k = 0; k <= i; k++)
                    Shape("Stud", PrimitiveType.Sphere, PadLocal(i) + new Vector3((k - i * 0.5f) * 0.3f, 0.05f, 0f), new Vector3(.2f, .12f, .2f), padOn);
            }
            BuildSparks();
            // The notes: worked out off the main thread (a second or two), heard once they are there.
            making = Task.Run(() =>
            {
                var all = new float[PianoSynth.Keys + 2][];
                for (int i = 0; i < PianoSynth.Keys; i++) all[i] = PianoSynth.Note(PianoSynth.LowestMidi + i);
                all[PianoSynth.Keys] = PianoSynth.Tick(true);
                all[PianoSynth.Keys + 1] = PianoSynth.Tick(false);
                return all;
            });
            if (Application.isBatchMode) return;   // no sound device there; the keys still count what is played
            voices = new AudioSource[Voices];
            filters = new AudioLowPassFilter[Voices];
            voiceUntil = new double[Voices];
            for (int i = 0; i < Voices; i++)
            {
                var go = new GameObject("Piano voice " + (i + 1));
                go.transform.SetParent(transform, false);
                go.transform.position = ToWorld(middle + Vector3.up);
                var a = go.AddComponent<AudioSource>();
                a.playOnAwake = false;
                a.spatialBlend = 0.25f;           // mostly its place in the stereo field, a little of where the camera is
                a.rolloffMode = AudioRolloffMode.Linear;
                a.minDistance = 10f;
                a.maxDistance = 90f;
                a.dopplerLevel = 0f;
                a.priority = 96;
                voices[i] = a;
                filters[i] = go.AddComponent<AudioLowPassFilter>();
            }
        }

        static int WhiteKey(int white) => 12 * (white / 7) + WhiteStep[white % 7];
        static string Name(int key) => new[] { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" }[key % 12] + (3 + key / 12);
        // The keyboard's own frame (the numbers of PracticeYardLayout: lowest note east, front north) turned and placed
        // in the yard.
        static readonly Vector3 Pivot = new Vector3(L.PianoEastX - L.PianoKeyWidth * 7.5f, 0f, (L.PianoFrontZ + L.PianoBackZ) * 0.5f);
        static readonly Quaternion Turn = Quaternion.Euler(0f, L.PianoYaw, 0f);
        public static Vector3 ToWorld(Vector3 own) => L.PianoPlace + Turn * (own - Pivot);
        public static Vector3 ToOwn(Vector3 world) => Quaternion.Inverse(Turn) * (world - L.PianoPlace) + Pivot;

        /// <summary>R900: the ground the keyboard takes on the map (x, z), its keys, its row of pads and the clone pads, and
        /// `margin` metres round it - where the practice bots do not go.</summary>
        public static Rect Area(float margin)
        {
            float x0 = Mathf.Min(L.PianoEastX - L.PianoKeyWidth * 15f, L.LoopClearPad.x) - margin, x1 = L.PianoEastX + margin;
            float z0 = L.PianoBackZ - margin, z1 = L.PianoFrontZ + 1.3f + 0.7f + margin;   // the pads' row and their round
            Vector3 a = ToWorld(new Vector3(x0, 0f, z0)), b = ToWorld(new Vector3(x1, 0f, z1));
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z), Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z));
        }

        static Vector3 PadLocal(int i) => new Vector3(L.PianoEastX - L.PianoKeyWidth * (3.5f + 4f * i), 0f, L.PianoFrontZ + 1.3f);
        public static Vector3 PadCentre(int i) => ToWorld(PadLocal(i));
        /// <summary>The middle of a key on the floor (the check stands a pawn there).</summary>
        public Vector3 KeyCentre(int key) => ToWorld(new Vector3(keyAt[key].x, 0f, black[key] ? keyAt[key].z : L.PianoFrontZ - 0.6f));

        /// <summary>The key under a point on the floor (0 .. 24), or -1 off the keyboard.</summary>
        public static int KeyAt(Vector3 point)
        {
            point = ToOwn(point);
            if (point.z > L.PianoFrontZ || point.z < L.PianoBackZ) return -1;
            float along = (L.PianoEastX - point.x) / L.PianoKeyWidth;
            if (along < 0f || along >= 15f) return -1;
            int white = Mathf.FloorToInt(along);
            if (point.z < L.PianoBlackFrontZ)
            {
                // Between two white keys at the back: the black key, where there is one.
                int edge = Mathf.RoundToInt(along);
                if (edge >= 1 && edge <= 14 && Mathf.Abs(along - edge) * L.PianoKeyWidth < L.PianoBlackWidth * 0.5f + 0.04f)
                {
                    int step = WhiteStep[(edge - 1) % 7];
                    if (step != 4 && step != 11) return WhiteKey(edge - 1) + 1;
                }
            }
            return WhiteKey(white);
        }

        Material Made(Color color, float smooth)
        {
            var m = LitMaterials.NewLit(color, smooth);
            made.Add(m);
            return m;
        }

        Renderer Shape(string title, PrimitiveType shape, Vector3 at, Vector3 size, Material look)
        {
            var go = GameObject.CreatePrimitive(shape);
            Destroy(go.GetComponent<Collider>());
            go.name = title;
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(ToWorld(at), Turn);   // `at` in the keyboard's own frame
            go.transform.localScale = size;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = look;
            return r;
        }

        void OnDestroy()
        {
            foreach (var m in made) if (m != null) Destroy(m);
            if (sparkLook != null) Destroy(sparkLook);
            if (sparkDot != null) Destroy(sparkDot);
            if (notes != null) foreach (var clip in notes) if (clip != null) Destroy(clip);
            if (tickFirst != null) Destroy(tickFirst);
            if (tick != null) Destroy(tick);
        }

        /// <summary>A pawn that does not sound keys by standing on them (a clone: its recording plays instead).</summary>
        public void Ignore(RagdollPawn pawn, bool on = true)
        {
            if (pawn == null) return;
            if (on) ignored.Add(pawn); else ignored.Remove(pawn);
        }

        /// <summary>The colour of a key's note: round the octave once, C red.</summary>
        public static Color Hue(int key) => Color.HSVToRGB(key % 12 / 12f, 0.75f, 1f);

        // ------------------------------------------------------------------ the sound

        /// <summary>Sounds a key: how hard (0 .. 1), in `delay` seconds (0 now; a clone's recording gives the exact
        /// moment), the key lit in `color` when it sounds.</summary>
        public void Sound(int key, float hard, double delay, Color color)
        {
            if (key < 0 || key >= PianoSynth.Keys) return;
            NotesPlayed++;
            LastKey = key;
            if (delay <= 0.0) Light(key, color);
            else flashes.Add(new Flash { at = Time.timeAsDouble + delay, key = key, color = color });
            if (notes == null || voices == null) return;
            hard = Mathf.Clamp01(hard);
            Voice(notes[key], Mathf.Lerp(0.32f, 1f, hard) * Master, Mathf.Lerp(-0.55f, 0.55f, key / (PianoSynth.Keys - 1f)),
                  Mathf.Lerp(2600f, 21000f, hard * hard), delay, PianoSynth.NoteSeconds);
        }

        /// <summary>R1159 ②: something that is no pawn came down on the keys (a snowball), or rolls onto the next one (a big ball): the
        /// key sounds. Every screen works that out by itself, like the pawns' steps. `mine`: this PC's player threw it, and it
        /// counts for the tune it follows. False: there is no key there.</summary>
        public bool Struck(Vector3 at, float hard, bool mine = false)
        {
            int key = at.y < 0.35f && at.y > -0.3f ? KeyAt(at) : -1;
            if (key < 0) return false;
            Sound(key, hard, 0.0, Hue(key));
            if (mine) Followed(key);
            return true;
        }

        /// <summary>The metronome's tick, in `delay` seconds.</summary>
        public void Tick(bool first, double delay)
        {
            if (notes == null || voices == null) return;
            Voice(first ? tickFirst : tick, (first ? 0.6f : 0.42f) * Master, 0f, 21000f, delay, 0.1f);
        }

        void Voice(AudioClip clip, float volume, float pan, float cutoff, double delay, float lasts)
        {
            // The voice that has been silent longest (or, all sounding, the one nearest its end).
            double now = AudioSettings.dspTime;
            int pick = 0;
            for (int i = 1; i < Voices; i++) if (voiceUntil[i] < voiceUntil[pick]) pick = i;
            var a = voices[pick];
            a.Stop();
            a.clip = clip;
            a.volume = volume * GameSettings.Effects;
            a.panStereo = pan;
            filters[pick].cutoffFrequency = cutoff;
            if (delay > 0.0) a.PlayScheduled(now + delay); else a.Play();
            voiceUntil[pick] = now + Math.Max(0.0, delay) + lasts;
        }

        void Light(int key, Color color)
        {
            lit[key] = 1f;
            litColor[key] = color;
            if (sparks == null) return;
            var p = new ParticleSystem.EmitParams();
            for (int i = 0; i < 7; i++)
            {
                p.position = ToWorld(keyAt[key]) + new Vector3(UnityEngine.Random.Range(-0.25f, 0.25f), 0.1f, UnityEngine.Random.Range(-0.5f, 0.5f));
                p.velocity = new Vector3(UnityEngine.Random.Range(-0.5f, 0.5f), UnityEngine.Random.Range(1.6f, 3.2f), UnityEngine.Random.Range(-0.5f, 0.5f));
                p.startSize = UnityEngine.Random.Range(0.08f, 0.2f);
                p.startLifetime = UnityEngine.Random.Range(0.4f, 0.8f);
                p.startColor = color;
                sparks.Emit(p, 1);
            }
        }

        void BuildSparks()
        {
            sparkDot = new Texture2D(32, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[32 * 32];
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    float r = new Vector2((x + 0.5f) / 16f - 1f, (y + 0.5f) / 16f - 1f).magnitude;
                    byte v = (byte)(Mathf.Pow(Mathf.Clamp01(1f - r), 2f) * 255f);
                    px[y * 32 + x] = new Color32(v, v, v, v);
                }
            sparkDot.SetPixels32(px);
            sparkDot.Apply(false, true);
            sparkLook = LitMaterials.NewAdditiveParticles(sparkDot, Color.white);
            if (sparkLook == null) return;
            if (sparkLook.HasProperty("_BaseMap")) sparkLook.SetTexture("_BaseMap", sparkDot);
            var go = new GameObject("Key sparks");
            go.transform.SetParent(transform, false);
            sparks = go.AddComponent<ParticleSystem>();
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = sparks.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 400;
            main.gravityModifier = 0.35f;
            var emission = sparks.emission;
            emission.enabled = false;
            var shape = sparks.shape;
            shape.enabled = false;
            var fade = sparks.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            var draw = go.GetComponent<ParticleSystemRenderer>();
            draw.sharedMaterial = sparkLook;
            draw.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            draw.receiveShadows = false;
            sparks.Play();
        }

        // ------------------------------------------------------------------ every frame

        void Update()
        {
            float now = Time.time, dt = Time.deltaTime;
            if (making != null && making.IsCompleted)
            {
                if (making.Status == TaskStatus.RanToCompletion)
                {
                    var all = making.Result;
                    var clips = new AudioClip[PianoSynth.Keys];
                    for (int i = 0; i < PianoSynth.Keys; i++) clips[i] = Clip("Piano " + Name(i), all[i]);
                    tickFirst = Clip("Tick (first)", all[PianoSynth.Keys]);
                    tick = Clip("Tick", all[PianoSynth.Keys + 1]);
                    notes = clips;
                }
                else Debug.LogWarning("[PracticeYard] 건반 소리를 만들지 못했습니다: " + making.Exception);
                making = null;
            }
            // The pawns on the keys.
            var mine = course != null && !course.Local.Mounted ? course.Pawn : null;
            foreach (var pawn in RagdollPawn.All)
            {
                if (pawn == null || pawn.Hips == null || !pawn.isActiveAndEnabled || ignored.Contains(pawn)) continue;
                if (!steps.TryGetValue(pawn, out var step)) steps[pawn] = step = new Step();
                Vector3 hips = pawn.Hips.position;
                int key = hips.y < OnHeight && hips.y > -0.3f ? KeyAt(hips) : -1;
                bool on = key >= 0;
                if (on && (key != step.key || !step.on) && now - step.at > Retrigger)
                {
                    // Landing: by how fast it came down. Stepping across: by how fast it goes.
                    Vector3 v = pawn.Hips.linearVelocity;
                    float hard = !step.on ? Mathf.Clamp(0.5f + Mathf.Max(0f, -v.y) * 0.12f, 0.5f, 1f)
                                          : Mathf.Clamp(0.5f + new Vector2(v.x, v.z).magnitude * 0.05f, 0.5f, 0.9f);
                    step.at = now;
                    Sound(key, hard, 0.0, Hue(key));
                    Played?.Invoke(pawn, key, hard);
                    if (pawn == mine) Followed(key);
                }
                step.key = on ? key : -1;
                step.on = on;
            }
            // The keys' light: fading, the key sunk a little while it is bright; the tune's next key glowing.
            double clock = Time.timeAsDouble;
            for (int i = flashes.Count - 1; i >= 0; i--)
                if (clock >= flashes[i].at) { Light(flashes[i].key, flashes[i].color); flashes.RemoveAt(i); }
            int next = song >= 0 ? Songs[song][songAt] : -1;
            for (int i = 0; i < PianoSynth.Keys; i++)
            {
                if (keys[i] == null) continue;
                lit[i] = Mathf.MoveTowards(lit[i], 0f, dt / 0.45f);
                Color glow = litColor[i] * (lit[i] * lit[i] * 2.2f);
                if (i == next) glow += new Color(1f, .75f, .15f) * (0.9f + 0.6f * Mathf.Sin(now * 7f));
                block.SetColor(EmissionId, glow);
                keys[i].SetPropertyBlock(block);
                Vector3 at = keyAt[i];
                at.y -= 0.01f * lit[i];
                keys[i].transform.position = ToWorld(at);
            }
            Card(mine, now);
        }

        AudioClip Clip(string title, float[] samples)
        {
            var clip = AudioClip.Create(title, samples.Length, 1, PianoSynth.Rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        // ------------------------------------------------------------------ the tunes to follow, and the card

        void Card(RagdollPawn mine, float now)
        {
            var hud = PracticeYardHud.Current;
            Vector3 at = mine != null && mine.Hips != null ? ToOwn(mine.Hips.position) : Vector3.one * 1e5f;   // in the keyboard's own frame
            float wide = L.PianoKeyWidth * 15f;
            bool near = at.y < 2.5f && at.x > L.PianoEastX - wide - 2.5f && at.x < L.PianoEastX + 2.5f && at.z > L.PianoBackZ - 1f && at.z < L.PianoFrontZ + 3.2f;
            int pad = -1;
            for (int i = 0; i < 3 && near; i++)
                if (new Vector2(at.x - PadLocal(i).x, at.z - PadLocal(i).z).magnitude < L.ChessPadRadius + 0.15f) pad = i;
            if (near) songIdleAt = now;
            else if (song >= 0 && now - songIdleAt > 8f) EndSong(false);   // walked away from the tune
            if (near && !CardTaken)
            {
                shown = true;
                if (song < 0) hud?.Coach(Loc.T("큰 건반"), Loc.T("건반을 밟아 연주해 보세요. 앞의 금빛 발판에서 따라 칠 곡을 고를 수 있어요"), 0f);
                else
                {
                    bool again = songAt > 0 && Songs[song][songAt] == Songs[song][songAt - 1];
                    hud?.Coach(Loc.F("큰 건반: {0}", Loc.T(SongNames[song])),
                               again ? Loc.T("같은 건반을 한 번 더! 제자리에서 점프하세요") : Loc.T("빛나는 건반을 차례로 밟으세요"), songAt / (float)Songs[song].Length);
                }
            }
            else if (shown) { shown = false; if (!CardTaken) hud?.Coach(null, null, 0f); }
            if (pad >= 0 && now - padToldAt > 4f)
            {
                padToldAt = now;
                hud?.Notice(Loc.F("{1} 키를 누르면 ‘{0}’ 따라 치기를 시작합니다", Loc.T(SongNames[pad]), "[" + GameSettings.KeyCap(GameKey.Grab) + "]"), 3f);
            }
            bool free = Application.isFocused && !GameMenu.IsOpen && !ChatBox.KeysHeld && !SettingsWindow.IsOpen && !NameScreen.Showing;
            bool grab = free && GameSettings.Held(GameKey.Grab);
            bool pressed = grab && !grabWas;
            grabWas = grab;
            if (pressed && pad >= 0) StartSong(pad);
        }

        /// <summary>Starts a tune to follow (0 .. 2).</summary>
        public void StartSong(int which)
        {
            song = Mathf.Clamp(which, 0, Songs.Length - 1);
            songAt = wrong = 0;
            songIdleAt = Time.time;
            for (int i = 0; i < 3; i++) if (pads[i] != null) pads[i].sharedMaterial = i == song ? padOn : padOff;
            PracticeYardHud.Current?.Notice(Loc.F("‘{0}’ 따라 치기! 빛나는 건반을 밟으세요", Loc.T(SongNames[song])), 3f);
        }

        // The player sounded a key while following a tune.
        void Followed(int key)
        {
            if (song < 0) return;
            if (key != Songs[song][songAt]) { wrong++; return; }
            if (++songAt >= Songs[song].Length) EndSong(true);
        }

        /// <summary>The keys of a tune, in order (the check follows them).</summary>
        public static int[] SongKeys(int which) => Songs[which];

        /// <summary>The check: the player's step on a key while a tune is followed.</summary>
        public void FollowForTest(int key) => Followed(key);

        void EndSong(bool finished)
        {
            if (song < 0) return;
            int was = song;
            song = -1;
            for (int i = 0; i < 3; i++) if (pads[i] != null) pads[i].sharedMaterial = padOff;
            if (!finished) return;
            SongsDone++;
            // A little flourish: the chord of C, rolled upward.
            Color gold = new Color(1f, .8f, .25f);
            Sound(12, 0.8f, 0.25, gold); Sound(16, 0.8f, 0.37, gold); Sound(19, 0.8f, 0.49, gold); Sound(24, 0.9f, 0.61, gold);
            PracticeYardHud.Current?.Notice(wrong == 0 ? Loc.F("‘{0}’ 완벽한 연주예요!", Loc.T(SongNames[was]))
                                                       : Loc.F("‘{0}’ 연주를 마쳤어요 (틀린 건반 {1}개)", Loc.T(SongNames[was]), wrong), 4f);
        }
    }
}
