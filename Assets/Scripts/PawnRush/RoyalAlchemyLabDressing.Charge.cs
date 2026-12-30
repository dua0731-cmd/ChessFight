using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // What the still draws off the floor and blows out again (R1122, 2026-12-29; the user: "바닥에 있는 연기나 잔여물이 가운데 증류관을 타고 올라가서 투구
    // 뚜껑이랑 이 출구 쪽에 발사되는 연출을 넣고 싶어 타고 올라갈 때 이 가운데 통에 연금술 에너지가 올라가는 장면 과하지 않게 해서 만들어줘"): smoke and flakes of the three
    // quarters run in to the cauldron and up into its cracks (Draught.cs) and round the neck; the seams between the neck's staves light up from the bottom to
    // the top; the valve's lid jumps and lets some of it out; the beak pipe glows from inside as the rest runs along it, and the spout over the exit
    // blows. SpoutBlast's times (RoyalAlchemyLabTimes.Spout...): a spent charge goes out at the valve - a high puff, the lid thrown up -
    // and the pipe stays dark, so that who looks up knows which it will be. Two meshes, a draw each (AlchemyCharge, AlchemyPuff), and Draught.cs's two.
    public sealed partial class AlchemyAir
    {
        public const double Drawn0 = 11.0;                              // s before it is out a charge begins to gather (AlchemyPuff.shader's)
        static readonly int ChargesId = Shader.PropertyToID("_AlchemyCharges");
        static readonly Color Exit = new Color(.16f, .95f, .48f), White = new Color(.95f, .92f, .78f), Warm = new Color(.86f, .80f, .30f);

        // Where al_still.py ran the beak pipe and turned the helmet (x, its y = z - 40, height, radius; radius, height).
        static readonly Vector4[] Beak =
        {
            B(0f, 6f, 29.3f, 2.42f), B(0f, 6.08f, 30.15f, 2.02f), B(-.06f, 6.75f, 31.1f, 1.70f), B(-.22f, 8.2f, 31.85f, 1.50f), B(-.52f, 10.4f, 31.95f, 1.37f), B(-1.2f, 14f, 31.1f, 1.23f),
            B(-2.4f, 19.8f, 28.9f, 1.08f), B(-3.3f, 26f, 26.4f, .97f), B(-2.6f, 31.5f, 24.8f, .86f), B(-1f, 35.8f, 23.9f, .77f), B(-.12f, 37.6f, 23f, .70f), B(0f, 38f, 21.78f, .64f),
        };
        static readonly Vector4[] Bulb =
        {
            B(4.15f, 23.95f, 0f, 0f), B(4.45f, 24.2f, 0f, 0f), B(4.25f, 24.45f, 0f, 0f), B(4.85f, 24.85f, 0f, 0f), B(5.48f, 25.5f, 0f, 0f), B(5.74f, 26.2f, 0f, 0f), B(5.5f, 27f, 0f, 0f), B(4.75f, 27.75f, 0f, 0f),
            B(3.75f, 28.35f, 0f, 0f), B(2.95f, 28.9f, 0f, 0f), B(2.5f, 29.5f, 0f, 0f),
        };
        static readonly Vector3 Still = new Vector3(0f, 0f, 6f), Valve = new Vector3(0f, 29.15f, 1.9f), Mouth = new Vector3(0f, 21.7f, 38f);

        static Vector4 B(float x, float y, float z, float w) => new Vector4(x, y, z, w);

        readonly Vector4[] charges = new Vector4[3];
        Transform frame, lid;

        void Charges(RoyalAlchemyLabDressing d, bool weak)
        {
            frame = d.Frame;
            var glow = d.Named("AL_Charge");
            Draw("AL charge light", glow, Lights());
            Draw("AL charge smoke", d.Named("AL_Puff"), Puffs(weak ? .5f : 1f));
            Draught(d, weak);
            if (glow == null) return;
            foreach (Transform t in frame.GetComponentsInChildren<Transform>(true))        // the grey ones
                if (t.name == "AL exit spout") foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true)) r.enabled = false;
        }

        // Each of the three keeps its place in the array from its first smoke to its last.
        void PoseCharges(double time)
        {
            long last = RoyalAlchemyLabTimes.Spout(time);
            double since = RoyalAlchemyLabTimes.SinceFire(RoyalAlchemyLabTimes.Pulse, RoyalAlchemyLabTimes.SpoutPhase, time);
            float hop = 0f;
            for (int j = since < 4.0 ? 0 : 1, k = 0; k < 3; j++, k++)
            {
                long n = last + j;
                double before = RoyalAlchemyLabTimes.Pulse * j - since;
                bool full = RoyalAlchemyLabTimes.SpoutFull(n);
                charges[(int)RoyalAlchemyLabTimes.Mod(n, 3.0)] = new Vector4((float)before, full ? 1f : 0f, (float)RoyalAlchemyLabTimes.Mod(n * .6180339887, 1.0), 0f);
                // the lid: up at once, down again, one small bounce
                float t = (float)(RoyalAlchemyLabTimes.SpoutPipe - before), air = full ? .42f : .62f;
                if (t > 0f && t < air) hop = (full ? .42f : 1.25f) * 4f * (t / air) * (1f - t / air);
                else if (t >= air && t < air * 1.4f) hop = (full ? .05f : .16f) * 4f * ((t - air) / (air * .4f)) * (1f - (t - air) / (air * .4f));
            }
            Shader.SetGlobalVectorArray(ChargesId, charges);
            if (lid == null) lid = Lid(frame);
            if (lid == null) return;
            lid.localPosition = Vector3.up * hop;
            lid.localRotation = Quaternion.Euler(-hop * 14f, 0f, hop * 6f) * Quaternion.Euler(0f, 180f, 0f);
        }

        static Transform Lid(Transform from)
        {
            if (from == null) return null;
            foreach (Transform t in from.GetComponentsInChildren<Transform>(true)) if (t.name == "AL_StillLid (model)") return t;
            return null;
        }

        // The quarters' colours by where it stands round the still; between silver and gold, in the south, champagne.
        static Color Side(float angle)
        {
            float x = Mathf.Cos(angle), z = Mathf.Sin(angle), w = Mathf.Max(0f, -x) + .35f * Mathf.Max(0f, -z), e = Mathf.Max(0f, x) + .35f * Mathf.Max(0f, -z), n = 1.15f * Mathf.Max(0f, z);
            w *= w; e *= e; n *= n;
            return (Silver * w + Gold * e + Green * n) / (w + e + n);
        }

        static Mesh Lights()
        {
            var at = new List<Vector3>();
            var normal = new List<Vector3>();
            var colour = new List<Color>();
            var uv = new List<Vector4>();
            var f = new List<int>();
            void Add(Vector3 p, Vector3 n, Color c, float across, float along, double before, float kind) { at.Add(p); normal.Add(n); colour.Add(c); uv.Add(new Vector4(across, along, (float)before, kind)); }
            // rows of `wide` + 1 points each, row after row
            void Weave(int first, int rows, int wide)
            {
                for (int r = 0; r + 1 < rows; r++)
                    for (int i = 0; i < wide; i++)
                    {
                        int a = first + r * (wide + 1) + i, b = a + wide + 1;
                        f.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                    }
            }

            // the neck's eighteen seams
            const float low = 5.3f, high = 23.35f;
            for (int k = 0; k < 18; k++)
            {
                float a = 2f * Mathf.PI * k / 18f;
                Vector3 n = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), side = new Vector3(-n.z, 0f, n.x);
                int first = at.Count;
                for (int r = 0; r <= 18; r++)
                {
                    float y = Mathf.Lerp(low, high, r / 18f);
                    double before = RoyalAlchemyLabTimes.SpoutPipe + .25 + (RoyalAlchemyLabTimes.SpoutClimb - RoyalAlchemyLabTimes.SpoutPipe - .25) * (1.0 - (y - 4.6) / 18.75);
                    for (int i = -1; i <= 1; i++) Add(Still + n * (i == 0 ? 4.035f : 4.035f) + side * (.34f * i) + Vector3.up * y, n, Side(a), i, y + k * 3.7f, before, 0f);
                }
                Weave(first, 19, 2);
            }
            // the helmet
            {
                var line = Smooth(Bulb, 2);
                int first = at.Count;
                for (int r = 0; r < line.Count; r++)
                {
                    Vector4 q = line[r], t = line[Mathf.Min(r + 1, line.Count - 1)] - line[Mathf.Max(r - 1, 0)];
                    for (int i = 0; i <= 28; i++)
                    {
                        float a = 2f * Mathf.PI * i / 28f;
                        Vector3 way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), n = (way * t.y - Vector3.up * t.x).normalized;
                        Add(Still + way * q.x + Vector3.up * q.y + n * .05f, n, Color.Lerp(Side(a), Warm, .6f), i * 2f / 28f, q.y, RoyalAlchemyLabTimes.SpoutPipe + .25 - .30 * r / (line.Count - 1), 2f);
                    }
                }
                Weave(first, line.Count, 28);
            }
            // the beak pipe
            {
                var line = Smooth(Beak, 5);
                var on = new List<Vector3>();
                foreach (var q in line) on.Add(new Vector3(q.x, q.z, q.y));
                float all = 0f, run = 0f;
                for (int r = 1; r < on.Count; r++) all += Vector3.Distance(on[r - 1], on[r]);
                Vector3 u = Vector3.right;
                int first = at.Count;
                for (int r = 0; r < on.Count; r++)
                {
                    if (r > 0) run += Vector3.Distance(on[r - 1], on[r]);
                    Vector3 way = (on[Mathf.Min(r + 1, on.Count - 1)] - on[Mathf.Max(r - 1, 0)]).normalized;
                    u = Vector3.ProjectOnPlane(u, way).normalized;
                    Vector3 v = Vector3.Cross(way, u);
                    float share = run / all;
                    Color c = Color.Lerp(Warm, Exit, Mathf.SmoothStep(0f, 1f, share * 1.6f));
                    for (int i = 0; i <= 14; i++)
                    {
                        float a = 2f * Mathf.PI * i / 14f;
                        Vector3 n = u * Mathf.Cos(a) + v * Mathf.Sin(a);
                        Add(on[r] + n * (line[r].w + .04f), n, c, i * 2f / 14f, run, RoyalAlchemyLabTimes.SpoutPipe * (1f - share), 1f);
                    }
                }
                Weave(first, on.Count, 14);
            }
            // the valve's own, upwards
            {
                int first = at.Count;
                for (int r = 0; r <= 8; r++)
                {
                    float k = r / 8f, wide = .62f + .55f * k * k;
                    for (int i = 0; i <= 18; i++)
                    {
                        float a = 2f * Mathf.PI * i / 18f;
                        Vector3 n = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        Add(Valve + Vector3.down * .5f + Vector3.up * (3.2f * k) + n * wide, n, Color.Lerp(Side(a), Warm, .35f), i * 2f / 18f, 3.2f * k, 0.0, 5f);
                    }
                }
                Weave(first, 9, 18);
            }
            // the jet under its mouth, one inside the other, and where it meets the floor
            foreach (float size in new[] { .55f, 1f })
            {
                int first = at.Count;
                for (int r = 0; r <= 10; r++)
                {
                    float k = r / 10f, y = Mathf.Lerp(Mouth.y, 17.66f, k), wide = size * (.55f + .30f * k + .55f * k * k * k * k);
                    for (int i = 0; i <= 18; i++)
                    {
                        float a = 2f * Mathf.PI * i / 18f;
                        Vector3 n = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        Add(new Vector3(Mouth.x, y, Mouth.z) + n * wide, n, size < 1f ? Color.Lerp(Exit, White, .6f) : Exit, i * 2f / 18f, Mouth.y - y, 0.0, 3f);
                    }
                }
                Weave(first, 11, 18);
            }
            {
                int first = at.Count;
                for (int r = 0; r <= 6; r++)
                    for (int i = 0; i <= 28; i++)
                    {
                        float a = 2f * Mathf.PI * i / 28f, k = r / 6f, out_ = 2.7f * k;
                        var p = new Vector3(Mouth.x + Mathf.Cos(a) * out_, 17.67f, Mouth.z + Mathf.Sin(a) * out_);
                        Add(new Vector3(p.x, p.y, Mathf.Min(p.z, 39.98f)), Vector3.up, Color.Lerp(Color.Lerp(Exit, White, .4f), Exit, k), k, 1.3f * Mathf.Sin(3f * a), 0.0, 4f);
                    }
                Weave(first, 7, 28);
            }
            var m = new Mesh();
            m.SetVertices(at); m.SetNormals(normal); m.SetColors(colour); m.SetUVs(0, uv); m.SetTriangles(f, 0);
            m.bounds = new Bounds(new Vector3(0f, 18f, 20f), new Vector3(16f, 32f, 44f));
            return m;
        }

        // al_still.py's curve().
        static List<Vector4> Smooth(Vector4[] p, int each)
        {
            Vector4 At(int i) => i < 0 ? 2f * p[0] - p[1] : i >= p.Length ? 2f * p[p.Length - 1] - p[p.Length - 2] : p[i];
            var into = new List<Vector4>();
            for (int i = 0; i + 1 < p.Length; i++)
                for (int k = 0; k < each; k++)
                {
                    float t = k / (float)each;
                    Vector4 a = At(i - 1), b = At(i), c = At(i + 1), d = At(i + 2);
                    into.Add(.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t)));
                }
            into.Add(p[p.Length - 1]);
            return into;
        }

        static Mesh Puffs(float share)
        {
            var made = new Sheets();
            var chance = new System.Random(17);
            float R() => (float)chance.NextDouble();
            var three = new[] { Silver, Gold, new Color(.10f, .80f, .40f) };
            int Of(int n) => Mathf.Max(1, Mathf.RoundToInt(n * share));
            // the squares' own place is the bounds' middle: the shader puts them where they are
            void One(Vector3 from, Color c, int kind, bool spark, int charge, float late, float size) =>
                made.Square(Vector3.zero, from, c, R(), R(), new Vector4(kind + (spark ? 10 : 0), charge, late, size));
            // three strips round the neck, a turn and a quarter each, silver, gold and green
            for (int k = 0; k < 3; k++)
            {
                const int parts = 46;
                float start = new[] { 200f, 320f, 80f }[k] * Mathf.Deg2Rad, along = 0f;
                Vector3 On(float q, float r) { float a = start + 1.25f * 2f * Mathf.PI * q; return Still + new Vector3(Mathf.Cos(a) * r, Mathf.Lerp(5.4f, 23.2f, q), Mathf.Sin(a) * r); }
                for (int i = 0; i <= parts; i++)
                {
                    float q = i / (float)parts, r = 4.42f;
                    Vector3 p = On(q, r), out_ = Vector3.ProjectOnPlane(p - Still, Vector3.up).normalized, way = (On(q + .01f, r) - On(q - .01f, r)).normalized, side = Vector3.Cross(way, out_);
                    if (i > 0) along += Vector3.Distance(p, On(q - 1f / parts, r));
                    double before = RoyalAlchemyLabTimes.SpoutPipe + .25 + (RoyalAlchemyLabTimes.SpoutClimb - RoyalAlchemyLabTimes.SpoutPipe - .25) * (1.0 - (p.y - 4.6) / 18.75);
                    float wide = .62f + .30f * Mathf.Sin(q * 9f + k * 2f);
                    made.Row(p - side * wide, p + side * wide, out_, three[k], along, new Vector4((float)before, .37f * k), new Vector4(4f, 0f, 0f, 0f), i > 0);
                }
            }
            for (int charge = 0; charge < 3; charge++)
            {
                // flakes off the floor of the west, the north and the east; the entry's side is bare
                int n = Of(110);
                for (int i = 0; i < n; i++)
                {
                    float a = Mathf.Lerp(-70f, 200f, (i + R()) / n) * Mathf.Deg2Rad;
                    One(new Vector3(a, 15.5f + 5.5f * R(), 0f), Side(a + 1.4f), 0, true, charge, 1.5f * R(), .028f + .03f * R());
                }
                for (int i = 0; i < Of(24); i++) One(Valve, Color.Lerp(three[i % 3], White, .2f), 1, false, charge, .48f * R(), .85f + .5f * R());
                for (int i = 0; i < Of(30); i++) One(Valve, three[i % 3] * 1.1f, 1, true, charge, .22f * R(), .04f + .035f * R());
                for (int i = 0; i < Of(28); i++) One(Mouth, Color.Lerp(i % 5 == 0 ? Gold : i % 5 == 1 ? Silver : three[2], White, .15f), 2, false, charge, .60f * R(), .62f + .38f * R());
                for (int i = 0; i < Of(44); i++) One(Mouth, i % 4 == 0 ? Gold : i % 4 == 1 ? Silver : Exit, 2, true, charge, .62f * R(), .035f + .03f * R());
                for (int i = 0; i < Of(16); i++) One(Mouth, Exit, 3, true, charge, .75f * R(), .03f + .025f * R());
            }
            return made.Make(new Bounds(new Vector3(0f, 14f, 14f), new Vector3(60f, 56f, 64f)));
        }
    }
}
