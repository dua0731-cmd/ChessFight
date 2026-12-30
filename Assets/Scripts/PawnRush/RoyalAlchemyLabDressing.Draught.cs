using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // How the still drinks what lies on the hall's floor (R1122, 2026-12-29; the user of the clouds that crept in before: "빨려 들어가는게 멋이 없어 지금
    // 뭔가 구름이 빨려 들어가는 느낌이라 연금술실 처럼 멋있게 빨려 들어가면 좋겠어"). For each charge (SpoutBlast's times, s before it is out):
    //   10.9 .. 8.9  twelve signs round the still's foot light up one after another - gold's in the east, silver's in the west, copper's in the
    //                north, lead's at the entry, the elements, salt, sulphur and quicksilver between them;
    //   10.9 .. 8.2  molten silver, gold and emerald race in over the floor in a whirl, faster and faster, each turning into the colour of
    //                the quarter it runs through;
    //    8.2 .. 7.4  they leap over the rail on to the belly and soak into its cracks;
    //    7.4 .. 6.0  the light runs up through every crack (al_veins.py) to the collar, where the neck's seams take it on (Charge.cs).
    // Two meshes: the liquid (AlchemyLiquid) and its light (AlchemyCharge, kinds 6 to 9). Pictures only.
    public sealed partial class AlchemyAir
    {
        const float Floor = -8.9f, Leap = 14.8f;                        // over the slabs; how far out they leave the floor
        const double Gather = 10.9, Off = 8.2, In = 7.4, Up = 5.95;     // s before the charge is out

        void Draught(RoyalAlchemyLabDressing d, bool weak)
        {
            var text = Resources.Load<TextAsset>("RoyalAlchemyLab/Models/Still/veins");
            var land = new List<Vector3>();
            var skin = new List<Vector3>();
            var veins = new List<List<(Vector3 at, Vector3 normal, float share)>>();
            if (text != null)
                foreach (string line in text.text.Split('\n'))
                {
                    string[] w = line.Trim().Split(' ');
                    if (w.Length < 2) continue;
                    if (w[0] == "V") { veins.Add(new List<(Vector3, Vector3, float)>()); continue; }
                    int i = w[0] == "L" ? 1 : 0;
                    float N(int k) => float.Parse(w[i + k], CultureInfo.InvariantCulture);
                    Vector3 p = new Vector3(N(0), N(1), N(2)), n = new Vector3(N(3), N(4), N(5));
                    if (i == 1) { land.Add(p); skin.Add(n); } else veins[veins.Count - 1].Add((p, n, N(6)));
                }
            var streams = Streams(land, skin);
            Draw("AL draught liquid", d.Named("AL_Liquid"), Liquid(streams, weak));
            Draw("AL draught light", d.Named("AL_Charge"), DraughtLight(streams, veins));
        }

        struct Drop { public Vector3 at; public double before; public float share, along; }

        // In over the floor, once round a third of the still, and up on to the belly.
        static List<List<Drop>> Streams(List<Vector3> land, List<Vector3> skin)
        {
            var into = new List<List<Drop>>();
            var chance = new System.Random(23);
            float R() => (float)chance.NextDouble();
            for (int s = 0; s < land.Count; s++)
            {
                Vector3 to = land[s] - Still;
                float end = Mathf.Atan2(to.z, to.x) - (.40f + .30f * R()), sweep = Mathf.Lerp(1.9f, 2.8f, R()), out0 = Mathf.Lerp(17.4f, 20.2f, R());
                double late = .45 * R();
                var line = new List<Drop>();
                Vector3 On(float u)
                {
                    float r = Mathf.Lerp(out0, Leap, u), a = end - sweep * (1f - u);
                    r += .35f * Mathf.Sin(u * 9f + s * 2.1f) * u * (1f - u) * 4f;
                    return Still + new Vector3(Mathf.Cos(a) * r, Floor, Mathf.Sin(a) * r);
                }
                const int floor = 84, leap = 44;
                for (int i = 0; i <= floor; i++)
                {
                    float u = i / (float)floor;
                    // it starts slowly and is drawn faster and faster
                    line.Add(new Drop { at = On(u), before = Off + (Gather - late - Off) * (1.0 - System.Math.Pow(u, 1.0 / 1.7)) });
                }
                Vector3 a0 = On(1f), way = (On(1f) - On(.97f)).normalized, side = Vector3.ProjectOnPlane(to, Vector3.up).normalized;
                Vector3 b0 = a0 + way * 5.5f - side * .3f + Vector3.up * (.6f + 1.6f * R()), c0 = land[s] + side * (2.4f + 1.2f * R()) - way * 1.2f + Vector3.up * (2.6f + 2.6f * R()), d0 = land[s] - skin[s] * .12f;
                for (int i = 1; i <= leap; i++)
                {
                    float u = i / (float)leap, v = 1f - u;
                    line.Add(new Drop { at = a0 * (v * v * v) + b0 * (3f * v * v * u) + c0 * (3f * v * u * u) + d0 * (u * u * u), before = Off + (In - Off) * u });
                }
                float run = 0f;
                for (int i = 0; i < line.Count; i++)
                {
                    var q = line[i];
                    if (i > 0) run += Vector3.Distance(q.at, line[i - 1].at);
                    q.along = run; q.share = i / (float)(line.Count - 1);
                    line[i] = q;
                }
                into.Add(line);
            }
            return into;
        }

        static Color Of(Vector3 p) => Side(Mathf.Atan2(p.z - Still.z, p.x - Still.x));

        // The liquid is one metal or another, with little between them: lime green ropes looked like grass.
        static Color Metal(Vector3 p)
        {
            Vector3 q = (p - Still).normalized;
            float w = Mathf.Pow(Mathf.Max(0f, -q.x) + .35f * Mathf.Max(0f, -q.z), 7f), e = Mathf.Pow(Mathf.Max(0f, q.x) + .35f * Mathf.Max(0f, -q.z), 7f), n = Mathf.Pow(1.15f * Mathf.Max(0f, q.z), 7f);
            return (new Color(.78f, .88f, 1f) * w + new Color(1f, .68f, .15f) * e + new Color(.02f, .74f, .42f) * n) / (w + e + n + 1e-6f);
        }

        // Each stream a rope of three: one thick, two thin ones wound round it. The shader gives them their thickness as a charge passes.
        static Mesh Liquid(List<List<Drop>> streams, bool weak)
        {
            var at = new List<Vector3>();
            var normal = new List<Vector3>();
            var colour = new List<Color>();
            var a = new List<Vector4>();
            var b = new List<Vector4>();
            var f = new List<int>();
            int step = weak ? 2 : 1;
            for (int s = 0; s < streams.Count; s++)
                for (int k = 0; k < (weak ? 1 : 3); k++)
                {
                    var line = streams[s];
                    int first = at.Count, rows = 0, wide = k == 0 && !weak ? 7 : 4;
                    Vector3 u = Vector3.up;
                    for (int i = 0; i < line.Count; i += step)
                    {
                        Drop q = line[i], p0 = line[Mathf.Max(i - 1, 0)], p1 = line[Mathf.Min(i + 1, line.Count - 1)];
                        if (k > 0 && i < 8) continue;
                        Vector3 way = (p1.at - p0.at).normalized;
                        u = Vector3.ProjectOnPlane(u, way).normalized;
                        Vector3 v = Vector3.Cross(way, u), centre = q.at;
                        float thick = (k == 0 ? .20f : k == 1 ? .09f : .065f) * Mathf.Lerp(1f, .72f, Mathf.InverseLerp(.6f, 1f, q.share));
                        if (k > 0)
                        {
                            float turn = q.along * (k == 1 ? .62f : -.45f) + s * 1.7f + k * Mathf.PI, off = (k == 1 ? .42f : .62f) * Mathf.Sin(Mathf.PI * Mathf.Pow(q.share, .6f));
                            centre += v * (Mathf.Cos(turn) * off) + u * (Mathf.Abs(Mathf.Sin(turn)) * off * .7f);
                        }
                        float speed = (float)((p1.along - p0.along) / System.Math.Max(p0.before - p1.before, .001));
                        for (int j = 0; j <= wide; j++)
                        {
                            float t = 2f * Mathf.PI * j / wide;
                            at.Add(centre); normal.Add(u * Mathf.Cos(t) + v * Mathf.Sin(t)); colour.Add(Metal(centre));
                            a.Add(new Vector4(q.along, (float)q.before - .06f * k, thick, s * .37f + k * .71f));
                            b.Add(new Vector4(way.x, way.y, way.z, speed * (q.share < .03f || k > 0 && i < 12 ? -1f : 1f)));
                        }
                        rows++;
                    }
                    for (int r = 0; r + 1 < rows; r++)
                        for (int j = 0; j < wide; j++)
                        {
                            int p = first + r * (wide + 1) + j, q = p + wide + 1;
                            f.AddRange(new[] { p, p + 1, q, q, p + 1, q + 1 });
                        }
                }
            var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(at); m.SetNormals(normal); m.SetColors(colour); m.SetUVs(0, a); m.SetUVs(1, b); m.SetTriangles(f, 0);
            m.bounds = new Bounds(new Vector3(0f, -2f, 6f), new Vector3(46f, 18f, 46f));
            return m;
        }

        static Mesh DraughtLight(List<List<Drop>> streams, List<List<(Vector3 at, Vector3 normal, float share)>> veins)
        {
            var at = new List<Vector3>();
            var normal = new List<Vector3>();
            var colour = new List<Color>();
            var uv = new List<Vector4>();
            var f = new List<int>();
            float run = 0f;
            bool goes = false;
            void Row(Vector3 p, Vector3 way, Vector3 n, float half, Color c, double before, float kind)
            {
                Vector3 side = Vector3.Cross(n, way).normalized * half;
                int i = at.Count;
                for (int k = -1; k < 2; k++) { at.Add(p + side * k); normal.Add(n); colour.Add(c); uv.Add(new Vector4(k, run, (float)before, kind)); }
                if (goes) f.AddRange(new[] { i - 3, i, i - 2, i - 2, i, i + 1, i - 2, i + 1, i - 1, i - 1, i + 1, i + 2 });
                goes = true;
            }
            // the belly's cracks
            foreach (var v in veins)
            {
                goes = false;
                for (int i = 0; i < v.Count; i++)
                {
                    if (i > 0) run += Vector3.Distance(v[i].at, v[i - 1].at);
                    Row(v[i].at, v[Mathf.Min(i + 1, v.Count - 1)].at - v[Mathf.Max(i - 1, 0)].at, v[i].normal, .42f, Of(v[i].at), In - (In - Up) * v[i].share, 6f);
                }
            }
            // what the streams throw on the floor under them
            foreach (var s in streams)
            {
                goes = false;
                for (int i = 0; i < s.Count && s[i].at.y < Floor + .5f; i += 2)
                {
                    run = s[i].along;
                    Row(s[i].at + Vector3.up * .02f, s[Mathf.Min(i + 1, s.Count - 1)].at - s[Mathf.Max(i - 1, 0)].at, Vector3.up, 1.15f, Of(s[i].at), s[i].before, 9f);
                }
            }
            // the ring and its signs; kind 8 turns
            void Stroke(List<Vector2> line, System.Func<Vector2, Vector3> put, float half, System.Func<Vector2, double> when, float kind)
            {
                goes = false;
                for (int i = 0; i < line.Count; i++)
                {
                    Vector3 p = put(line[i]), way = put(line[Mathf.Min(i + 1, line.Count - 1)]) - put(line[Mathf.Max(i - 1, 0)]);
                    if (i > 0) run += Vector3.Distance(p, put(line[i - 1]));
                    Row(p, way, Vector3.up, half, Of(p), when(line[i]), kind);
                }
            }
            double Lit(float degrees) => Gather - 2.0 * Mathf.Repeat(degrees + 90f, 360f) / 360.0;       // once round from the entry, the way it whirls
            Vector3 Ring(Vector2 q) => Still + new Vector3(Mathf.Cos(q.x * Mathf.Deg2Rad) * q.y, Floor, Mathf.Sin(q.x * Mathf.Deg2Rad) * q.y);   // degrees, metres out
            List<Vector2> Hoop(float r, float from, float to, float every) { var l = new List<Vector2>(); int n = Mathf.Max(1, Mathf.CeilToInt((to - from) / every)); for (int i = 0; i <= n; i++) l.Add(new Vector2(Mathf.Lerp(from, to, i / (float)n), r)); return l; }
            foreach (float r in new[] { 14.35f, 17.5f }) Stroke(Hoop(r, -90f, 269.99f, 3f), Ring, .24f, q => Lit(Mathf.Min(q.x, 269.9f)), 7f);
            for (int k = 0; k < 12; k++) Stroke(Hoop(17.95f, k * 30f - 90f + 3f, k * 30f - 60f - 3f, 3f), Ring, .15f, q => Lit(q.x), 7f);
            for (int k = 0; k < 72; k++) Stroke(new List<Vector2> { new Vector2(k * 5f - 90f, 13.45f), new Vector2(k * 5f - 90f, k % 6 == 0 ? 14.15f : 13.75f) }, Ring, k % 6 == 0 ? .22f : .15f, q => Lit(q.x), 8f);
            Stroke(Hoop(13.35f, -90f, 269.99f, 3f), Ring, .17f, q => Lit(Mathf.Min(q.x, 269.9f)), 8f);
            for (int k = 0; k < 12; k++)
            {
                float degrees = k * 30f;
                foreach (var line in Signs[k])
                    Stroke(line, q => Ring(new Vector2(degrees - q.x * 1.15f / 15.92f * Mathf.Rad2Deg, 15.92f + q.y * 1.15f)), .26f, q => Lit(degrees) - .08, 7f);
            }
            var m = new Mesh();
            m.SetVertices(at); m.SetNormals(normal); m.SetColors(colour); m.SetUVs(0, uv); m.SetTriangles(f, 0);
            m.bounds = new Bounds(new Vector3(0f, -2f, 6f), new Vector3(46f, 16f, 46f));
            return m;
        }

        // The signs of the alchemists, from the east round by the north: strokes in a box of -1 .. 1, y away from the still.
        static readonly List<Vector2>[][] Signs =
        {
            new[] { Bow(0f, 0f, .85f, 0f, 360f), Bow(0f, 0f, .13f, 0f, 360f) },                                                                         // gold, the sun
            new[] { Line(-.85f, -.7f, .85f, -.7f, 0f, .85f, -.85f, -.7f) },                                                                               // fire
            new[] { Line(-.62f, -.02f, .62f, -.02f, 0f, 1f, -.62f, -.02f), Line(0f, -.02f, 0f, -1f), Line(-.38f, -.52f, .38f, -.52f) },                    // sulphur
            new[] { Bow(0f, .42f, .52f, 0f, 360f), Line(0f, -.10f, 0f, -1f), Line(-.40f, -.55f, .40f, -.55f) },                                          // copper, Venus
            new[] { Bow(0f, .14f, .42f, 0f, 360f), Line(0f, -.28f, 0f, -1f), Line(-.34f, -.64f, .34f, -.64f), Bow(0f, .96f, .40f, 195f, 345f) },          // quicksilver
            new[] { Line(-.85f, -.7f, .85f, -.7f, 0f, .85f, -.85f, -.7f), Line(-.62f, .02f, .62f, .02f) },                                                 // air
            new[] { Bow(0f, 0f, .85f, 50f, 310f), Bow(.80f, 0f, .70f, 111.5f, 248.5f) },                                                                 // silver, the moon
            new[] { Line(-.85f, .7f, .85f, .7f, 0f, -.85f, -.85f, .7f) },                                                                                 // water
            new[] { Bow(0f, 0f, .80f, 0f, 360f), Line(-.80f, 0f, .80f, 0f) },                                                                             // salt
            new[] { Line(-.28f, 1f, -.28f, -.62f), Line(-.62f, .62f, .14f, .62f), Bow(.12f, -.05f, .40f, 180f, -45f), Line(.40f, -.33f, .16f, -.92f) },    // lead, Saturn
            new[] { Line(-.85f, .7f, .85f, .7f, 0f, -.85f, -.85f, .7f), Line(-.62f, -.02f, .62f, -.02f) },                                                 // earth
            new[] { Bow(-.22f, -.22f, .58f, 0f, 360f), Line(.19f, .19f, .88f, .88f), Line(.40f, .88f, .88f, .88f, .88f, .40f) },                          // iron, Mars
        };

        static List<Vector2> Bow(float x, float y, float r, float from, float to)
        {
            var into = new List<Vector2>();
            int n = Mathf.Max(6, Mathf.CeilToInt(Mathf.Abs(to - from) * Mathf.Sqrt(r) / 18f));
            for (int i = 0; i <= n; i++) { float a = Mathf.Lerp(from, to, i / (float)n) * Mathf.Deg2Rad; into.Add(new Vector2(x + Mathf.Cos(a) * r, y + Mathf.Sin(a) * r)); }
            return into;
        }

        // Straight from corner to corner: close by each corner a point, so that the strip does not pinch where it turns.
        static List<Vector2> Line(params float[] xy)
        {
            var into = new List<Vector2>();
            for (int i = 0; i + 3 < xy.Length; i += 2)
            {
                Vector2 a = new Vector2(xy[i], xy[i + 1]), b = new Vector2(xy[i + 2], xy[i + 3]);
                if (i == 0) into.Add(a);
                into.Add(Vector2.Lerp(a, b, .08f)); into.Add(Vector2.Lerp(a, b, .92f)); into.Add(b);
            }
            return into;
        }
    }
}
