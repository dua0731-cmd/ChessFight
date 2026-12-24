using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;

namespace ChessFight.PawnRush
{
    // The great stone jar over the head of one of the two stairs and its waves of clear water (물 층계, R1131 v8, 12-25; v6 and v7 of 12-24
    // had a giant candle there and hot wax). All of it is the shared clock's and the seed's (RoyalChapelRules.Stair), so nothing is sent.
    //   What one sees   a spout fills the jar, the full jar tips in its yoke, the water falls over its lip, and as it reaches the
    //                   steps the wave sets off: just as high at each place as the rule has it at this moment, so it goes over the
    //                   shells, hangs before their hollows and dies at the grating by itself (its shape: ChapelWaveSheet). One sees
    //                   through it; near the camera, and before the player's own pawn, the shader thins it more (_ChapelOwn:
    //                   ChapelPawnShade).
    //   Whom it takes   (the PC that simulates the characters) whoever's hips are in it: knocked over once a wave, then carried
    //                   along, down the stair and round the shells, till it has run on past him.
    // This object lies in the section's frame, as the rule's places do; the west stair's is that frame's mirror image (its x turned
    // round), for the rule has only the east one's places. So directions go to the world by TransformVector.
    public sealed class ChapelWave : MonoBehaviour
    {
        [SerializeField] ChapelRound round;
        [SerializeField] int side;                            // 0 the east stair, 1 the west one
        [SerializeField] MeshFilter sheet, fall;              // the wave on the steps, the water falling from the jar
        [SerializeField] Transform jar, bowlful, spout;       // the jar hung in its yoke (it tips about its own x), what is in it, what fills it
        [SerializeField] Vector3 lands;                       // where the water comes down on the steps
        [SerializeField] Vector2 lip;                         // the jar's lip in its own frame: metres out, metres up

        int Seed => round != null ? round.Seed : 1;

        public int Side => side;

        // Whom a wave takes, how far up the stair (on the PC that simulates the characters; for the checks), and how many since the
        // round began.
        public event Action<ICharacterDriver, double> Took;
        public int Taken { get; private set; }

        public void Configure(ChapelRound seed, int stair, MeshFilter waves, MeshFilter curtain, Transform hung, Transform inIt, Transform filling, Vector2 rim, Vector3 steps)
        {
            round = seed;
            side = stair;
            sheet = waves;
            fall = curtain;
            jar = hung;
            bowlful = inIt;
            spout = filling;
            lip = rim;
            lands = steps;
            upright = hung.localRotation;
            standsUp = true;
        }

        // ------------------------------------------------------------------ whom it takes

        sealed class One
        {
            public Vector3 Was;                               // his hips a step ago
            public double At = double.NaN;                    // when that was
            public long Wave = long.MinValue;                 // the wave that knocked him over last
            public bool In;                                   // carried by it now
            public float StruckAt = -9f;
        }

        readonly List<ICharacterDriver> near = new List<ICharacterDriver>(), gone = new List<ICharacterDriver>();
        readonly Dictionary<ICharacterDriver, One> known = new Dictionary<ICharacterDriver, One>();
        double judged = double.NaN;

        const float Reach = 12.5f, StrikeAgain = .5f;
        // How high over the steps it bears whom it carries, a part of its own height, and at most.
        const float Bears = .5f, BearsMost = .5f;

        void FixedUpdate()
        {
            if (!ObstacleClock.Authority) return;
            double now = ObstacleClock.Now, since = RC.WaveSince(now, Seed, side), last = judged;
            judged = now;
            if (!RC.WaveRuns(since)) return;
            long wave = RC.WaveNumber(now, Seed, side);
            RC.FontPoint((RC.StairA0 + RC.StairA1) / 2, RC.StairMid - 1.5, out double mx, out double mz);
            ChapelReach.Near(transform.TransformPoint(new Vector3((float)mx, 2.4f, (float)mz)), Reach, near);
            foreach (var who in near)
            {
                if (!known.TryGetValue(who, out var one)) known[who] = one = new One();
                var hips = transform.InverseTransformPoint(ChapelReach.Hips(who));
                bool followed = one.At == last;
                var was = one.Was;
                one.Was = hips;
                one.At = now;
                Place(hips, out double s, out double r, out double over);
                double high = RC.WaveRound(since, s, r, over);
                if (!(one.In && one.Wave == wave && high > RC.WaveHold && over < Math.Max(high, RC.PawnHips) + .15))
                {
                    one.In = high > RC.WaveCatch && high > over;
                    if (!one.In && followed)
                    {
                        // Half a step ago, half way: whoever dives at it and it at him close at fourteen metres a second.
                        Place((was + hips) * .5f, out double hs, out double hr, out double ho);
                        one.In = RC.WaveTakes(since - (now - last) / 2, hs, hr, ho);
                    }
                    if (!one.In) continue;
                }
                double a = RC.StairAngle(s);
                bool first = one.Wave != wave;
                if (first || !ChapelReach.Down(who) && Time.time - one.StruckAt > StrikeAgain)
                {
                    one.Wave = wave;
                    one.StruckAt = Time.time;
                    var push = first ? Down(a, r, RC.WavePush, 0, (float)RC.WaveLift) : Vector3.zero;
                    ChapelReach.Hit(who, this, transform.TransformVector(push), (float)RC.WaveKnock);
                    if (first)
                    {
                        Taken++;
                        Took?.Invoke(who, s);
                    }
                }
                Carry(who, a, s, r, over, high);
            }
            if (known.Count <= near.Count) return;
            gone.Clear();
            foreach (var pair in known)
                if (now - pair.Value.At > 2 * RC.WavePeriod || pair.Value.At > now) gone.Add(pair.Key);
            foreach (var who in gone) known.Remove(who);
        }

        // Where a point is on the stair: metres up it, metres out from the font's middle, metres over its slope.
        static void Place(Vector3 at, out double s, out double r, out double over)
        {
            double dx = at.x - RC.FontX, dz = at.z - RC.FontZ, a = Math.Atan2(dx, dz) * RC.Rad;
            r = Math.Sqrt(dx * dx + dz * dz);
            s = RC.StairS(a);
            over = at.y - RC.StairY(a);
        }

        // `down` m/s down the stair's slope at angle a, r out, `outward` m/s from the font's middle, `up` over that.
        static Vector3 Down(double a, double r, double down, double outward, float up)
        {
            double sin = RC.Sin(a), cos = RC.Cos(a), steep = RC.StairSlopeDegrees(r) / RC.Rad, level = down * Math.Cos(steep);
            return new Vector3((float)(cos * level + sin * outward), (float)(-down * Math.Sin(steep)) + up, (float)(-sin * level + cos * outward));
        }

        void Carry(ICharacterDriver who, double a, double s, double r, double over, double high)
        {
            var pawn = ChapelReach.Part<IMiniGamePawn>(who);
            if (pawn == null) return;
            RC.WaveFlow(s, r, out double down, out double outward);
            float bears = Mathf.Min(BearsMost, (float)high * Bears), up = Mathf.Clamp((bears - (float)over) * 4f, -1.5f, 1.6f);
            var flow = transform.TransformVector(Down(a, r, down, outward, up));
            pawn.AddVelocity((flow - pawn.HipsVelocity) * (float)RC.WaveGrip - Physics.gravity * Time.fixedDeltaTime);
        }

        // ------------------------------------------------------------------ what one sees

        const int FallRows = 22, FallAcross = 17;
        // The water in the jar: how far under its axis when it is all but empty, over it when it is full.
        const float Shallow = -.55f, Brim = 1.12f;

        [SerializeField] Quaternion upright = Quaternion.identity;
        [SerializeField] bool standsUp;
        Mesh wave, curtain;
        Renderer waveLook, curtainLook;
        readonly Vector3[] fallAt = new Vector3[FallRows * FallAcross], fallFacing = new Vector3[FallRows * FallAcross], fallUv = new Vector3[FallRows * FallAcross];
        readonly Color32[] fallTone = new Color32[FallRows * FallAcross];

        void OnDestroy()
        {
            if (wave != null) Destroy(wave);
            if (curtain != null) Destroy(curtain);
        }

        void Update() => Show(ObstacleClock.Now, false);

        // Everything one sees of it at a clock time (`all`: also what no camera is looking at).
        public void Show(double now, bool all = true)
        {
            int seed = Seed;
            double since = RC.WaveSince(now, seed, side);
            float tips = (float)RC.JarTips(since), full = (float)RC.JarFull(since);
            if (jar != null && standsUp)
            {
                // It trembles as it is about to go over.
                float shiver = tips > .05f && tips < .45f && full > .9f ? .012f * Mathf.Sin(Time.time * 41f) : 0f;
                jar.localRotation = upright * Quaternion.Euler((float)RC.JarTilt * (tips + shiver), 0f, 0f);
            }
            if (bowlful != null)
            {
                bool holds = full > .02f && tips < .6f;
                if (bowlful.gameObject.activeSelf != holds) bowlful.gameObject.SetActive(holds);
                if (holds) bowlful.localPosition = new Vector3(0f, Mathf.Lerp(Shallow, Brim, full), 0f);
            }
            if (spout != null)
            {
                bool fills = full < .995f && tips < .12f;
                if (spout.gameObject.activeSelf != fills) spout.gameObject.SetActive(fills);
            }
            if (sheet != null)
            {
                if (wave == null) Lay();
                bool runs = RC.WaveRuns(since);
                if (waveLook.enabled != runs) waveLook.enabled = runs;
                if (runs && (all || waveLook.isVisible)) Pour(since, RC.WaveNumber(now, seed, side));
            }
            if (fall != null)
            {
                if (curtain == null) Hang();
                RC.JarFall(since, out double head, out double tail);
                bool falls = head > tail;
                if (curtainLook.enabled != falls) curtainLook.enabled = falls;
                if (falls) Drop((float)head, (float)tail, tips, RC.WaveNumber(now, seed, side));
            }
        }

        static Mesh Grid(string name, int rows, int columns)
        {
            var mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            mesh.SetVertices(new Vector3[rows * columns]);
            var faces = new List<int>();
            for (int i = 0; i + 1 < rows; i++)
                for (int k = 0; k + 1 < columns; k++)
                {
                    int q = i * columns + k, u = q + columns;
                    faces.Add(q); faces.Add(u); faces.Add(u + 1); faces.Add(q); faces.Add(u + 1); faces.Add(q + 1);
                }
            mesh.SetTriangles(faces, 0, false);
            return mesh;
        }

        void Lay()
        {
            Shape = new ChapelWaveSheet();
            wave = new Mesh { name = "Cue water wave" };
            wave.MarkDynamic();
            wave.SetVertices(Shape.At);
            wave.SetTriangles(Shape.Faces, 0, false);
            RC.FontPoint((RC.StairA0 + RC.StairA1) / 2, 16, out double x, out double z);
            wave.bounds = new Bounds(new Vector3((float)x, 4f, (float)z), new Vector3(26f, 13f, 26f));
            sheet.sharedMesh = wave;
            waveLook = sheet.GetComponent<Renderer>();
        }

        // The wave's shape as last drawn (for the checks).
        public ChapelWaveSheet Shape { get; private set; }

        void Pour(double since, long number)
        {
            Shape.Fill(since, number);
            wave.SetVertices(Shape.At);
            wave.SetNormals(Shape.Facing);
            wave.SetUVs(0, Shape.Uv);
            wave.SetColors(Shape.Tone);
        }

        void Hang()
        {
            curtain = Grid("Cue water fall", FallRows, FallAcross);
            curtain.bounds = new Bounds(Vector3.Lerp(jar != null ? jar.localPosition : lands, lands, .5f), new Vector3(6f, 9f, 6f));
            fall.sharedMesh = curtain;
            curtainLook = fall.GetComponent<Renderer>();
        }

        // From the jar's lip, where it is just now, in a bow down to the steps: narrow and round at the lip, wide at the foot; `head` and
        // `tail` how much of that height the two ends of the water have fallen.
        void Drop(float head, float tail, float tips, long number)
        {
            if (jar == null) return;
            float tilt = (float)RC.JarTilt * tips * Mathf.Deg2Rad, sin = Mathf.Sin(tilt), cos = Mathf.Cos(tilt);
            var from = jar.localPosition + upright * new Vector3(0f, lip.y * cos - lip.x * sin, lip.y * sin + lip.x * cos);
            var way = lands - from;
            float down = -way.y;
            way.y = 0f;
            float far = way.magnitude;
            way /= Mathf.Max(.01f, far);
            var aside = new Vector3(way.z, 0f, -way.x);
            for (int k = 0; k < FallAcross; k++)
            {
                float u = 2f * k / (FallAcross - 1) - 1f, tongue = .5f + .5f * Mathf.Sin(u * 7f + number % 7), edge = Mathf.Sqrt(Mathf.Max(0f, 1f - u * u));
                float to = head < 1f ? head * (1f - .12f * tongue - .10f * u * u) : 1f, start = Mathf.Min(tail * (1f + .12f * tongue), to);
                for (int i = 0; i < FallRows; i++)
                {
                    float f = Mathf.Lerp(start, to, i / (FallRows - 1f)), wide = Mathf.Lerp(.46f, 1.15f, f), ripple = Mathf.Cos(u * 15f + f * 9f - (float)head * 5f);
                    // What it is thick by, square to its bow (roughly: out over the steps and up).
                    float fat = (.16f + .10f * f) * edge + .035f * ripple;
                    int q = i * FallAcross + k;
                    fallAt[q] = from + way * (far * Mathf.Pow(f, .62f) + fat * .8f) + aside * (u * wide) + Vector3.up * (fat * .45f - down * f);
                    fallFacing[q] = (way + Vector3.up * .35f + aside * (u * .9f + .35f * Mathf.Sin(u * 15f + f * 9f - (float)head * 5f))).normalized;
                    fallUv[q] = new Vector3(u * wide, f * 5f, 1f);
                    float foam = .30f + .45f * u * u + .5f * f * f + .5f * Mathf.Clamp01(1f - (to - f) * 5f);
                    fallTone[q] = new Color32((byte)(255f * Mathf.Clamp01(foam)), 255, 255, 120);
                }
            }
            curtain.SetVertices(fallAt);
            curtain.SetNormals(fallFacing);
            curtain.SetUVs(0, fallUv);
            curtain.SetColors(fallTone);
        }
    }
}
