using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush
{
    // The hall's air (R1122, 2026-12-29; the user: "바닥에 색 별로 연기가 깔리는 거랑 맞닿는 구역에 조화를 이루는 색 그리고 동적으로 실시간으로 연금술실 같이
    // 움직이는 연기 또는 그에 대한 잔 효과들 … 굴둑에서도 그 구역 연기가 나올 수 있게 해줘"): smoke that lies on the floor in the three quarters' colours,
    // thin smoke curling up from its cracks, silver flakes, gold sparks and green lights that rise out of the melt, and the two flues' smoke,
    // white and gold. All of it below the walks or over the flues, so that none is taken for the devices' steam. Four meshes, a draw each;
    // where everything is follows from the device clock in the shaders (AlchemyMist, AlchemyWisp, AlchemyMotes, AlchemyPlume). Pictures only.
    // And two more for what the still draws off that floor and blows out again (RoyalAlchemyLabDressing.Charge.cs).
    public sealed partial class RoyalAlchemyLabDressing
    {
        static readonly Action<RoyalAlchemyLabDressing> Air = d => d.gameObject.AddComponent<AlchemyAir>().Set(d);
    }

    public sealed partial class AlchemyAir : MonoBehaviour, IAlchemyPicture
    {
        // The clock the shaders read is back at 0 after so many seconds: everything's own beat fits in it a whole number of times.
        public const double Round = 240.0;
        public const float Top = -7.1f;                                 // of the smoke on the floor
        static readonly int Clock = Shader.PropertyToID("_AlchemyClock");

        // Linear.
        static readonly Color Silver = new Color(.80f, .88f, 1f), Gold = new Color(1f, .64f, .19f), Green = new Color(.07f, .70f, .34f);

        // x, z round the hall's middle: by the rivers and cracks of al_floor.py.
        static readonly Vector2[] WispsWest = { P(-31.6f, -4.2f), P(-26.8f, -10.6f), P(-20.2f, -16.4f), P(-33.6f, 18.8f), P(-15.4f, 4.4f), P(-22.6f, 21.0f) };
        static readonly Vector2[] WispsEast = { P(29.6f, -9.7f), P(21.4f, -13.4f), P(16.8f, -20.2f), P(34.6f, 11.4f), P(16.6f, -4.4f), P(36.6f, 0.6f) };
        static readonly Vector2[] WispsNorth = { P(-12.6f, 29.8f), P(5.0f, 30.4f), P(18.6f, 28.6f), P(28.6f, 19.8f), P(-20.6f, 27.4f), P(10.4f, 21.6f), P(-9.6f, 21.8f) };

        static Vector2 P(float x, float z) => new Vector2(x, z);

        public readonly List<Renderer> Drawn = new List<Renderer>();
        readonly List<Mesh> made = new List<Mesh>();
        Transform host;

        public void Set(RoyalAlchemyLabDressing d)
        {
            Vector2 c = RoyalAlchemyLabBuilder.HallC;
            host = new GameObject("AL air").transform;
            host.SetParent(d.Frame, false);
            host.localPosition = new Vector3(c.x, 0f, c.y);
            bool weak = Weak();
            var mist = d.Named("AL_Mist");
            if (mist != null) mist.SetFloat("_Steps", weak ? 3f : 6f);
            Draw("AL floor smoke", mist, Disc(39.75f));
            Draw("AL wisps", d.Named("AL_Wisp"), Wisps());
            Draw("AL motes", d.Named("AL_Motes"), Motes(weak ? .5f : 1f));
            Vector2 w = RoyalAlchemyLabBuilder.WestT - c, e = RoyalAlchemyLabBuilder.EastT - c;
            Draw("AL flue smoke", d.Named("AL_Plume"), Plumes(weak ? 14 : 24,
                (new Vector3(w.x, RoyalAlchemyLabBuilder.L1 + RoyalAlchemyLabBuilder.FlueH - .5f, w.y), new Vector3(-4.6f, 0f, 3.4f), Silver),
                (new Vector3(e.x, RoyalAlchemyLabBuilder.L3 + RoyalAlchemyLabBuilder.FlueH - .5f, e.y), new Vector3(4.6f, 0f, 3.4f), Gold)));
            Charges(d, weak);
            PosePicture(ObstacleClock.Now);
        }

        static bool Weak()
        {
            int q = QualitySettings.GetQualityLevel();
            var names = QualitySettings.names;
            return q >= 0 && q < names.Length && names[q].Contains("Mobile") || ChessFight.Game.GameSettings.Preset == 0;
        }

        void Update() => PosePicture(ObstacleClock.Now);

        public void PosePicture(double time)
        {
            Shader.SetGlobalFloat(Clock, (float)RoyalAlchemyLabTimes.Mod(time, Round));
            PoseCharges(time);
        }

        void OnDestroy()
        {
            foreach (var m in made) if (m != null) Destroy(m);
        }

        void Draw(string name, Material material, Mesh mesh)
        {
            made.Add(mesh);
            if (material == null) return;
            mesh.name = name;
            var go = new GameObject(name);
            go.transform.SetParent(host, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            Drawn.Add(r);
        }

        static Mesh Disc(float radius)
        {
            const int n = 64;
            var at = new Vector3[n + 1];
            var f = new int[n * 3];
            at[n] = new Vector3(0f, Top, 0f);
            for (int i = 0; i < n; i++)
            {
                float a = 2f * Mathf.PI * i / n;
                at[i] = new Vector3(Mathf.Sin(a) * radius, Top, Mathf.Cos(a) * radius);
                f[i * 3] = n; f[i * 3 + 1] = i; f[i * 3 + 2] = (i + 1) % n;
            }
            return new Mesh { vertices = at, triangles = f, bounds = new Bounds(new Vector3(0f, -8f, 0f), new Vector3(80f, 3f, 80f)) };
        }

        // Squares and strips under way: what each vertex needs is in its uvs (the shaders say what).
        sealed class Sheets
        {
            readonly List<Vector3> at = new List<Vector3>(), wind = new List<Vector3>();
            readonly List<Color> colour = new List<Color>();
            readonly List<Vector4> a = new List<Vector4>(), b = new List<Vector4>();
            readonly List<int> f = new List<int>();

            public void Square(Vector3 p, Vector3 lean, Color c, float s, float t, Vector4 own)
            {
                int n = at.Count;
                for (int i = 0; i < 4; i++) Add(p, lean, c, new Vector4(i == 0 || i == 3 ? -1f : 1f, i < 2 ? -1f : 1f, s, t), own);
                f.AddRange(new[] { n, n + 2, n + 1, n, n + 3, n + 2 });
            }

            public void Strip(Vector3 p, Color c, float s, float t, Vector4 own, int parts)
            {
                int n = at.Count;
                for (int i = 0; i <= parts; i++)
                    for (int k = -1; k < 2; k += 2) Add(p, Vector3.up, c, new Vector4(k, i / (float)parts, s, t), own);
                for (int i = 0; i < parts; i++, n += 2) f.AddRange(new[] { n, n + 2, n + 1, n + 1, n + 2, n + 3 });
            }

            // One more row of a strip that lies where it is: across -1 and 1, metres along, two of its own.
            public void Row(Vector3 left, Vector3 right, Vector3 lean, Color c, float along, Vector2 two, Vector4 own, bool goesOn)
            {
                int n = at.Count;
                Add(left, lean, c, new Vector4(-1f, along, two.x, two.y), own);
                Add(right, lean, c, new Vector4(1f, along, two.x, two.y), own);
                if (goesOn) f.AddRange(new[] { n - 2, n, n - 1, n - 1, n, n + 1 });
            }

            void Add(Vector3 p, Vector3 lean, Color c, Vector4 one, Vector4 own) { at.Add(p); wind.Add(lean); colour.Add(c); a.Add(one); b.Add(own); }

            public Mesh Make(Bounds bounds)
            {
                var m = new Mesh();
                m.SetVertices(at); m.SetNormals(wind); m.SetColors(colour); m.SetUVs(0, a); m.SetUVs(1, b); m.SetTriangles(f, 0);
                m.bounds = bounds;
                return m;
            }
        }

        static Mesh Wisps()
        {
            var made = new Sheets();
            var chance = new System.Random(5);
            float R() => (float)chance.NextDouble();
            foreach (var (spots, c) in new[] { (WispsWest, Silver), (WispsEast, Gold), (WispsNorth, Green) })
                foreach (var q in spots) made.Strip(new Vector3(q.x, RoyalAlchemyLabBuilder.Cellar + .02f, q.y), c, R(), R(), new Vector4(6.6f + 2.2f * R(), 1.5f + .5f * R(), 0f, 0f), 10);
            return made.Make(new Bounds(new Vector3(0f, -5f, 0f), new Vector3(80f, 12f, 80f)));
        }

        // Out of the melt: near the wisps' cracks for the most part, the rest anywhere in the quarter.
        static Mesh Motes(float share)
        {
            var made = new Sheets();
            var chance = new System.Random(11);
            float R() => (float)chance.NextDouble();
            void Quarter(int kind, int count, Vector2[] cracks, Func<Vector2, bool> mine)
            {
                for (int i = 0, tries = 0; i < count * share && tries < 9000; tries++)
                {
                    Vector2 q;
                    if (R() < .45f) { float a = 6.2832f * R(), r = 3.2f * Mathf.Sqrt(R()); q = cracks[chance.Next(cracks.Length)] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r; }
                    else { float a = 6.2832f * R(), r = 38.6f * Mathf.Sqrt(R()); q = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r; }
                    if (q.magnitude > 38.8f || !mine(q)) continue;
                    i++;
                    Vector4 own = kind == 0 ? new Vector4(0f, 14 + chance.Next(8), 7f + 13f * R(), .035f + .035f * R())
                                : kind == 1 ? new Vector4(1f, 34 + chance.Next(26), 5f + 12f * R() * R() + 2f, .028f + .03f * R())
                                            : new Vector4(2f, 13 + chance.Next(7), 5f + 11f * R(), .035f + .04f * R());
                    made.Square(new Vector3(q.x, RoyalAlchemyLabBuilder.Cellar + .2f, q.y), Vector3.up, Color.white, R(), R(), own);
                }
            }
            Quarter(0, 170, WispsWest, q => q.x < -4f && q.y > -24f && q.y < 18f);
            Quarter(1, 210, WispsEast, q => q.x > 4f && q.y > -24f && q.y < 18f);
            Quarter(2, 190, WispsNorth, q => q.y > 13f);
            return made.Make(new Bounds(new Vector3(0f, 2f, 0f), new Vector3(84f, 28f, 84f)));
        }

        static Mesh Plumes(int each, params (Vector3 mouth, Vector3 wind, Color colour)[] flues)
        {
            var made = new Sheets();
            var chance = new System.Random(3);
            foreach (var (mouth, wind, colour) in flues)
                for (int i = 0; i < each; i++)
                    made.Square(mouth, wind, colour, i / (float)each, (float)chance.NextDouble(), new Vector4(22f, 12.5f, 1.5f, 4.3f));   // 10.9 s from the mouth to nothing
            return made.Make(new Bounds(new Vector3(0f, 24f, 8f), new Vector3(90f, 34f, 34f)));
        }
    }
}
