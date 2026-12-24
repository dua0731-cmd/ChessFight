using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;

namespace ChessFight.PawnRush
{
    // The great candle over the stair after the font and its waves of hot wax (촛농 물결 층계, R1131 v6, 12-24, "촛농 물결로"). All
    // of it is the shared clock's and the seed's (RoyalChapelRules.Stair), so nothing is sent.
    //   What one sees   the flame flares and the brim swells, the wax runs over and falls down the candle's side, and as it reaches
    //                   the steps the wave sets off: one sheet drawn over the stair at just the height the rule gives each place at
    //                   this moment, so it parts at the shells and dies at the grating by itself.
    //   Whom it takes   (the PC that simulates the characters) whoever's hips are under it: knocked over once a wave, then carried
    //                   along, down the stair and round the shells, till it has run on past him.
    // This object lies in the section's frame, as the rule's places do.
    public sealed class ChapelWave : MonoBehaviour
    {
        [SerializeField] ChapelRound round;
        [SerializeField] MeshFilter sheet, fall;              // the wave on the steps, the wax falling from the candle
        [SerializeField] Transform flame, brim;               // each scaled about its foot
        [SerializeField] Vector3 candle;                      // the foot of its axis
        [SerializeField] float runsOver;                      // the side it runs over on, degrees from north
        [SerializeField] Vector3[] way = new Vector3[0];      // the wax's way down that side: metres out from the axis, metres up, half its width round the axis (radians)

        int Seed => round != null ? round.Seed : 1;

        // Whom a wave takes, how far up the stair (on the PC that simulates the characters; for the checks), and how many since the
        // round began.
        public event Action<ICharacterDriver, double> Took;
        public int Taken { get; private set; }

        public void Configure(ChapelRound seed, MeshFilter waves, MeshFilter curtain, Transform fire, Transform wax, Vector3 foot, float overSide, Vector3[] down)
        {
            round = seed;
            sheet = waves;
            fall = curtain;
            flame = fire;
            brim = wax;
            candle = foot;
            runsOver = overSide;
            way = down;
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

        const float Reach = 11f, StrikeAgain = .5f;
        // How high over the steps it bears whom it carries, a part of its own height, and at most.
        const float Bears = .5f, BearsMost = .5f;

        void FixedUpdate()
        {
            if (!ObstacleClock.Authority) return;
            double now = ObstacleClock.Now, since = RC.WaveSince(now, Seed), last = judged;
            judged = now;
            if (!RC.WaveRuns(since)) return;
            long wave = RC.WaveNumber(now, Seed);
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
                double high = RC.WaveHeight(since, s, r);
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
                    ChapelReach.Hit(who, this, transform.TransformDirection(push), (float)RC.WaveKnock);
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
            var flow = transform.TransformDirection(Down(a, r, down, outward, up));
            pawn.AddVelocity((flow - pawn.HipsVelocity) * (float)RC.WaveGrip - Physics.gravity * Time.fixedDeltaTime);
        }

        // ------------------------------------------------------------------ what one sees

        // The sheet's rows lie across the stair: Close ones CloseStep apart about the wave's front, the rest on fixed places of the
        // stair RowStep apart (so where the shells part it the edge stands still). Its columns: the skirt's foot and head at the
        // balustrade, then from there to the wall.
        const int Close = 15, Rows = 47, Across = 30, Columns = Across + 2;
        const double CloseStep = .06, CloseFrom = -.04, RowStep = .12;
        const float Sunk = .16f;                              // where there is no wax it lies hidden under the steps
        // The sheet is drawn from point to point, a hand's width apart: it has to be down so far before a shell's back, or its faces
        // would come up on the sill's near side, in the hollow. What one misses there the sill and the old wax at the shell's back hide.
        public const double ShortOfShells = .25;
        const int FallRows = 26, FallAcross = 19;

        Mesh wave, curtain;
        Renderer waveLook, curtainLook;
        readonly Vector3[] at = new Vector3[Rows * Columns], facing = new Vector3[Rows * Columns];
        readonly Vector2[] uv = new Vector2[Rows * Columns];
        readonly Color32[] tone = new Color32[Rows * Columns];
        readonly Vector3[] fallAt = new Vector3[FallRows * FallAcross], fallFacing = new Vector3[FallRows * FallAcross];
        readonly Vector2[] fallUv = new Vector2[FallRows * FallAcross];
        readonly Color32[] fallTone = new Color32[FallRows * FallAcross];
        float[] along = new float[0];

        void OnDestroy()
        {
            if (wave != null) Destroy(wave);
            if (curtain != null) Destroy(curtain);
        }

        void Update() => Show(ObstacleClock.Now);

        // Everything one sees of it at a clock time.
        public void Show(double now)
        {
            int seed = Seed;
            double since = RC.WaveSince(now, seed);
            float flare = (float)RC.CandleFlare(since), swell = (float)RC.CandleSwell(since), t = Time.time;
            if (flame != null)
            {
                float shiver = .05f * Mathf.Sin(t * 8.3f) + .03f * Mathf.Sin(t * 21f), wide = 1f + .3f * flare - shiver * .5f;
                flame.localScale = new Vector3(wide, 1f + .5f * flare + shiver * (1f + flare), wide);
            }
            if (brim != null) brim.localScale = new Vector3(1f + .06f * swell, .3f + 1.2f * swell + .06f * swell * Mathf.Sin(t * 17f), 1f + .06f * swell);
            if (sheet != null)
            {
                if (wave == null) Lay();
                bool runs = RC.WaveRuns(since);
                if (waveLook.enabled != runs) waveLook.enabled = runs;
                if (runs) Pour(since);
            }
            if (fall != null && way.Length > 1)
            {
                if (curtain == null) Hang();
                RC.CandleFall(since, out double head, out double tail);
                bool falls = head > tail;
                if (curtainLook.enabled != falls) curtainLook.enabled = falls;
                if (falls) Drop(head, tail, RC.WaveNumber(now, seed));
            }
        }

        static Mesh Grid(string name, int rows, int columns, bool turned)
        {
            var mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            mesh.SetVertices(new Vector3[rows * columns]);
            var faces = new List<int>();
            for (int i = 0; i + 1 < rows; i++)
                for (int k = 0; k + 1 < columns; k++)
                {
                    int q = i * columns + k, u = q + columns;
                    if (turned) { faces.Add(q); faces.Add(q + 1); faces.Add(u + 1); faces.Add(q); faces.Add(u + 1); faces.Add(u); }
                    else { faces.Add(q); faces.Add(u); faces.Add(u + 1); faces.Add(q); faces.Add(u + 1); faces.Add(q + 1); }
                }
            mesh.SetTriangles(faces, 0, false);
            return mesh;
        }

        void Lay()
        {
            wave = Grid("Cue wax wave", Rows, Columns, false);
            RC.FontPoint(47, 12, out double x, out double z);
            wave.bounds = new Bounds(new Vector3((float)x, 3f, (float)z), new Vector3(22f, 9f, 22f));
            sheet.sharedMesh = wave;
            waveLook = sheet.GetComponent<Renderer>();
        }

        void Pour(double since)
        {
            double front = RC.WaveFront(since), rest = Math.Floor((front + CloseFrom + (Close - 1) * CloseStep) / RowStep + 1) * RowStep;
            for (int i = 0; i < Rows; i++)
            {
                double s = i < Close ? front + CloseFrom + i * CloseStep : rest + (i - Close) * RowStep, a = RC.StairAngle(s), sin = RC.Sin(a), cos = RC.Cos(a), wall = RC.WallAt(a), floor = RC.StairY(a);
                for (int k = 1; k < Columns; k++)
                {
                    int q = i * Columns + k;
                    double r = RC.StairIn + .02 + (wall - RC.StairIn - .02) * Math.Max(0, k - 2) / (Across - 1), high = RC.WaveHeight(since, s, r, wall, ShortOfShells);
                    at[q] = new Vector3((float)(RC.FontX + r * sin), (float)(floor + (high < .015 ? -Sunk : high)), (float)(RC.FontZ + r * cos));
                    uv[q] = new Vector2((float)r, (float)(s - front));
                    tone[q] = new Color32(255, 255, 255, (byte)(255 - 255 * Math.Min(1, high / RC.WaveTall)));
                }
                int foot = i * Columns;
                at[foot] = at[foot + 1];
                at[foot].y = (float)floor - Sunk;
                uv[foot] = new Vector2(uv[foot + 1].x - (at[foot + 1].y - at[foot].y), uv[foot + 1].y);
                tone[foot] = new Color32(255, 255, 255, 255);
                facing[foot] = facing[foot + 1] = new Vector3((float)-sin, 0f, (float)-cos);
            }
            for (int i = 0; i < Rows; i++)
                for (int k = 2; k < Columns; k++)
                {
                    Vector3 up = at[Math.Min(i + 1, Rows - 1) * Columns + k] - at[Math.Max(i - 1, 0) * Columns + k], outward = at[i * Columns + Math.Min(k + 1, Columns - 1)] - at[i * Columns + Math.Max(k - 1, 2)];
                    facing[i * Columns + k] = Vector3.Cross(up, outward).normalized;
                }
            wave.SetVertices(at);
            wave.SetNormals(facing);
            wave.SetUVs(0, uv);
            wave.SetColors(tone);
        }

        void Hang()
        {
            curtain = Grid("Cue wax fall", FallRows, FallAcross, true);
            curtain.bounds = new Bounds(candle + Vector3.up * way[0].y * .7f, new Vector3(7f, way[0].y, 7f));
            fall.sharedMesh = curtain;
            curtainLook = fall.GetComponent<Renderer>();
            // How far along its way each point of it lies, 0 .. 1.
            along = new float[way.Length];
            for (int i = 1; i < way.Length; i++) along[i] = along[i - 1] + new Vector2(way[i].x - way[i - 1].x, way[i].y - way[i - 1].y).magnitude;
            for (int i = 1; i < way.Length; i++) along[i] /= along[way.Length - 1];
        }

        Vector3 Way(float u)
        {
            int i = 1;
            while (i < way.Length - 1 && along[i] < u) i++;
            return Vector3.Lerp(way[i - 1], way[i], Mathf.InverseLerp(along[i - 1], along[i], u));
        }

        void Drop(double head, double tail, long number)
        {
            for (int k = 0; k < FallAcross; k++)
            {
                float u = 2f * k / (FallAcross - 1) - 1f, tongue = .5f + .5f * Mathf.Sin(u * 8f + number % 7), edge = 1f - u * u;
                float to = (float)head * (head < 1 ? 1f - .13f * tongue - .10f * u * u : 1f), from = Mathf.Min((float)tail * (1f + .1f * tongue), to);
                for (int i = 0; i < FallRows; i++)
                {
                    float f = Mathf.Lerp(from, to, i / (FallRows - 1f));
                    var w = Way(f);
                    float turn = runsOver * Mathf.Deg2Rad + u * w.z, fat = .10f * Mathf.Sqrt(edge) + .035f * Mathf.Cos(u * 17f + f * 6f), sin = Mathf.Sin(turn), cos = Mathf.Cos(turn);
                    // Its lower end round and thick, its upper end running out thin.
                    fat *= Mathf.Clamp01((to - f) * 14f + .15f) * Mathf.Clamp01((f - from) * 6f + .2f);
                    int q = i * FallAcross + k;
                    fallAt[q] = candle + new Vector3(sin * (w.x + fat), w.y, cos * (w.x + fat));
                    fallFacing[q] = new Vector3(sin + cos * .5f * Mathf.Sin(u * 17f + f * 6f), .25f, cos - sin * .5f * Mathf.Sin(u * 17f + f * 6f)).normalized;
                    fallUv[q] = new Vector2(u * w.z * w.x, f * 8f - (float)head * 3f);
                    fallTone[q] = new Color32(255, 255, 255, (byte)(255 - 200 * Mathf.Clamp01(1f - (to - f) * 5f)));
                }
            }
            curtain.SetVertices(fallAt);
            curtain.SetNormals(fallFacing);
            curtain.SetUVs(0, fallUv);
            curtain.SetColors(fallTone);
        }
    }
}
