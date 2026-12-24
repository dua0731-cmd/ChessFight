using System.Collections.Generic;
using ChessFight.Game;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush
{
    /// <summary>
    /// The morning sun inside the grand banquet hall (BanquetMorning). The scene's sun is out in there: its shadows end 40 m
    /// from the camera and past them the shut hall would stand in full sun (GameCourses.Look.SunInside). This is that sun
    /// for the windows alone: one spot a long way out along the scene's own sun, so its rays run all but side by side and
    /// the pools lie where the real sun would lay them, with
    ///   a cookie   worked out from the hall's own numbers: only the rays through an arched window's glass, and of those
    ///              only the ones that land inside the hall, so none can reach the game before it, shadows or not;
    ///   shadows    from the real casements, tables and pieces, while the camera is in or by the hall;
    ///   shafts     a soft tube of lit air from each window down to its pool (Gfx Beam).
    /// The window numbers are bh_b7_hall_model.window_bay's and bh_b7_hall_assembly's.
    /// </summary>
    sealed class BanquetSunlight : MonoBehaviour
    {
        const float Away = 250f, Reach = 480f;      // metres from the windows' middle to the light, and the light's range
        const float GlassX = 32.55f, GlassZ = 72.55f, Foot = 20.2f, Spring = 27.1f, HalfWide = 1.75f;
        const float Near = 45f, ShadowsNear = 12f;  // metres out of the hall the light, then its shadows, come on
        static readonly Vector3 Middle = new Vector3(16f, 24.5f, 56f);
        static readonly Color Colour = new Color(1f, .955f, .885f), Air = new Color(1f, .97f, .92f);
        // The windows the sun reaches the floor through: the east wall's five northern ones, the north wall's four. The
        // two southern ones only lay it on the south wall and, through it, on the game before.
        static readonly float[] EastZ = { 26.06f, 36f, 45.94f, 55.89f, 65.83f }, NorthX = { -25.72f, -15.58f, 15.58f, 25.72f };

        Bounds hall;
        Light sun;
        Texture2D cookie;
        Material air;
        float power;
        readonly List<Renderer> shafts = new List<Renderer>();
        readonly List<Mesh> meshes = new List<Mesh>();

        public void Build(Bounds hall)
        {
            this.hall = hall;
            var scene = RenderSettings.sun;
            var way = transform.InverseTransformDirection(scene != null ? scene.transform.forward : GameSky.SunWay).normalized;
            // Not the morning this was made for (the sun from the east, the north and above): no sun through these windows.
            if (way.x > -.1f || way.y > -.2f || way.z > -.1f) return;

            var from = Middle - way * Away;
            float half = 0f;
            foreach (var w in Windows())
                foreach (float y in new[] { Foot, Spring + HalfWide })
                    half = Mathf.Max(half, Vector3.Angle(way, new Vector3(w.x, y, w.z) - from));
            half += .8f;

            var go = new GameObject("Morning sun through the windows (JY-gfx)");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = from;
            go.transform.localRotation = Quaternion.LookRotation(way, Vector3.up);
            sun = go.AddComponent<Light>();
            sun.type = LightType.Spot;
            sun.spotAngle = half * 2f;
            sun.innerSpotAngle = half * 1.98f;
            sun.range = Reach;
            sun.color = Colour;
            sun.cookie = cookie = Cookie(from, go.transform.localRotation, Mathf.Tan(half * Mathf.Deg2Rad));
            sun.shadowNearPlane = Away - 85f;
            sun.enabled = false;
            // The strength that gives 1 on a surface facing it at the windows' distance from the floor.
            float d = Away + 40f, end = 1f - Mathf.Pow(d / Reach, 4f);
            power = d * d / (end * end);

            Shafts(way);
        }

        static IEnumerable<Vector3> Windows()
        {
            foreach (float z in EastZ) yield return new Vector3(GlassX, 0f, z);
            foreach (float x in NorthX) yield return new Vector3(x, 0f, GlassZ);
        }

        // How far a point of a window's plane is inside its arch (metres; below 0 outside).
        static float Inside(float across, float y)
        {
            across = Mathf.Abs(across);
            return y > Spring ? HalfWide - Mathf.Sqrt(across * across + (y - Spring) * (y - Spring)) : Mathf.Min(HalfWide - across, y - Foot);
        }

        static Texture2D Cookie(Vector3 from, Quaternion turn, float tan)
        {
            const int n = 512;
            var pixels = new Color32[n * n];
            for (int row = 1; row < n - 1; row++)
                for (int col = 1; col < n - 1; col++)
                {
                    var ray = turn * new Vector3(((col + .5f) / n * 2f - 1f) * tan, ((row + .5f) / n * 2f - 1f) * tan, 1f);
                    float best = 0f;
                    float t = (GlassX - from.x) / ray.x;
                    var p = from + ray * t;
                    if (p.z < GlassZ)
                        foreach (float z in EastZ) best = Mathf.Max(best, Mathf.Clamp01(.5f + Inside(p.z - z, p.y) / .3f));
                    t = (GlassZ - from.z) / ray.z;
                    p = from + ray * t;
                    if (p.x < GlassX)
                        foreach (float x in NorthX) best = Mathf.Max(best, Mathf.Clamp01(.5f + Inside(p.x - x, p.y) / .3f));
                    // Only what comes down on the floor inside the south wall.
                    if (best > 0f) best *= Mathf.SmoothStep(0f, 1f, from.z + ray.z * (-from.y / ray.y) - .3f);
                    byte v = (byte)(best * 255f);
                    pixels[row * n + col] = new Color32(v, v, v, v);
                }
            var made = new Texture2D(n, n, TextureFormat.RGBA32, false, true)
            {
                name = "Banquet windows", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
            };
            made.SetPixels32(pixels);
            made.Apply(false, true);
            return made;
        }

        void Shafts(Vector3 way)
        {
            var shader = Shader.Find("ChessFight/Gfx Beam");
            if (shader == null) return;
            air = new Material(shader) { name = "Morning air (JY-gfx)", hideFlags = HideFlags.DontSave };
            air.SetColor("_Color", Air);
            air.SetFloat("_Soft", 3f);
            air.SetFloat("_Near", 5f);
            const int N = 28;
            float high = (Spring + HalfWide - Foot) * .5f, y0 = Foot + high;
            foreach (var w in Windows())
            {
                bool east = w.x == GlassX;
                // The first window's pool runs out under the south wall: its lit air would show without a pool.
                var at = new Vector3(east ? w.x - .6f : w.x, y0, east ? w.z : w.z - .6f);
                float length = at.y / -way.y;
                if (at.z + way.z * length < 2f) continue;
                if (at.x + way.x * length < hall.min.x) length = (hall.min.x - at.x) / way.x;
                var along = east ? Vector3.forward : Vector3.right;
                var vertices = new List<Vector3>();
                var normals = new List<Vector3>();
                var uv = new List<Vector2>();
                var triangles = new List<int>();
                for (int i = 0; i <= N; i++)
                {
                    float a = i * Mathf.PI * 2f / N;
                    var rim = along * (Mathf.Cos(a) * HalfWide * .9f) + Vector3.up * (Mathf.Sin(a) * high * .95f);
                    var tangent = along * (-Mathf.Sin(a) * HalfWide) + Vector3.up * (Mathf.Cos(a) * high);
                    var normal = Vector3.Cross(tangent, way).normalized;
                    if (Vector3.Dot(normal, rim) < 0f) normal = -normal;
                    for (int k = 0; k < 2; k++)
                    {
                        vertices.Add(at + rim + way * (k * length));
                        normals.Add(normal);
                        uv.Add(new Vector2(i / (float)N, k * .85f));
                    }
                    if (i == N) break;
                    int v = i * 2;
                    triangles.AddRange(new[] { v, v + 2, v + 1, v + 1, v + 2, v + 3 });
                }
                var mesh = new Mesh { name = "Morning shaft (JY-gfx)", hideFlags = HideFlags.DontSave };
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                meshes.Add(mesh);
                var go = new GameObject("Morning shaft (JY-gfx)");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = air;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                r.enabled = false;
                shafts.Add(r);
            }
        }

        /// <summary>Every frame, by the rig: the pools' strength (1: full light on a surface facing the sun) and the lit air's.</summary>
        public void Drive(bool on, float strength, float shaft)
        {
            if (sun == null) return;
            bool near = on && ZoneLight.Inside(transform, hall, Near) > 0f;
            sun.enabled = near && strength > 0f;
            sun.intensity = strength * power;
            sun.shadows = near && ZoneLight.Inside(transform, hall, ShadowsNear) > 0f ? LightShadows.Soft : LightShadows.None;
            foreach (var r in shafts) if (r != null) r.enabled = near && shaft > 0f;
            if (air != null) air.SetFloat("_Strength", shaft);
        }

        void OnDestroy()
        {
            foreach (var m in meshes) if (m != null) Destroy(m);
            if (air != null) Destroy(air);
            if (cookie != null) Destroy(cookie);
        }
    }
}
