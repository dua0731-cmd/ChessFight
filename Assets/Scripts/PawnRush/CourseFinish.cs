using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush
{
    // Render-only infill, in each builder's local frame. No primitive colliders or additional scene searches.
    public sealed partial class CourseFinish : MonoBehaviour
    {
        enum Place { Garden, Yard, Stairs, Banquet, War }
        Place place;
        Transform root => transform.parent;
        readonly Dictionary<(Material, bool, int), Surface> groups = new();
        readonly List<Mesh> owned = new();
        readonly List<Material> materials = new();

        internal static void Attach(PawnRushSection section)
        {
            string n = section.name;
            Place id;
            if (n.Contains("1-1_RoyalWaterGarden")) id = Place.Garden;
            else if (n.Contains("1-2_RoyalCarriageYard")) id = Place.Yard;
            else if (n.Contains("2-1_GrandStairHall"))
            {
                // The picture is whole, nothing to fill in; the editor keeps it for the look switch (GameGfx).
                if (GrandStairHallPicture.On && !Application.isEditor) return;
                id = Place.Stairs;
            }
            else if (n.Contains("2-4_GrandBanquetHall")) id = Place.Banquet;
            else if (n.Contains("Final_WarRoom")) id = Place.War;
            else return; // The enclosed observatory needs only its existing light plan.
            var go = new GameObject("Course architecture");
            go.transform.SetParent(section.transform, false);
            go.AddComponent<CourseFinish>().place = id;
        }

        IEnumerator Start()
        {
            // Let the section's own Start finish dressing its meshes.
            yield return null;
            var seen = new HashSet<Material>();
            var slots = new List<Material>();
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                renderer.GetSharedMaterials(slots);
                foreach (var mat in slots)
                    if (mat && seen.Add(mat)) materials.Add(mat);
            }
            switch (place)
            {
                case Place.Garden: Garden(); break;
                case Place.Yard: Yard(); break;
                case Place.Stairs: Stairs(); break;
                case Place.Banquet: Banquet(); break;
                case Place.War: War(); break;
            }
            foreach (var pair in groups)
            {
                var (mat, shadow, _) = pair.Key;
                var mesh = pair.Value.Build();
                owned.Add(mesh);
                var go = new GameObject("Masonry " + mat.name);
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = mat;
                renderer.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
            groups.Clear();
            materials.Clear();
        }

        Material Mat(string fragment)
        {
            foreach (var m in materials)
                if (m.name.IndexOf(fragment, System.StringComparison.OrdinalIgnoreCase) >= 0) return m;
            return null;
        }

        void OnDestroy()
        {
            foreach (var mesh in owned) if (mesh) Destroy(mesh);
        }

        // Bound batches locally so camera cutaways never see an entire hollow hall as one solid object.
        Surface Batch(Material mat, bool shadow, int part = 0)
        {
            if (!groups.TryGetValue((mat, shadow, part), out var surface))
                groups.Add((mat, shadow, part), surface = new Surface());
            return surface;
        }

        void Disc(Material mat, float x, float y, float z, float radius, int sides = 96)
        {
            if (!mat) return;
            var surface = Batch(mat, false, 32 * Mathf.RoundToInt(z / 25));
            var centre = new Vector3(x,y,z);
            Vector3 At(int i)
            {
                float a = i * (Mathf.PI * 2f / sides);
                return centre + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * radius;
            }
            for (int i = 0; i < sides; ++i) surface.Face(Vector3.up, centre, At(i), At(i+1));
        }

        void Roof(Material mat, float x, float y, float z, float sx, float sy, float sz) =>
            Box(mat, x,y,z, sx,sy,sz, shadow:true);

        void Box(Material mat, float x, float y, float z, float sx, float sy, float sz,
                 float bevel = 0, float yaw = 0, bool shadow = false)
        {
            if (!mat) return;
            int region = Mathf.RoundToInt(x / 20) + 32 * Mathf.RoundToInt(z / 25);
            var s = Batch(mat, shadow, region);
            var centre = new Vector3(x,y,z);
            var q = Quaternion.Euler(0, yaw, 0);
            var half = new Vector3(sx,sy,sz) * .5f;
            float b = Mathf.Min(bevel, Mathf.Min(half.x, Mathf.Min(half.y, half.z)) * .9f);
            var h = half - Vector3.one * b;
            Vector3 Axis(int i) => q * (i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward);
            for (int i = 0; i < 3; i++)
            {
                int j = (i+1)%3, k = (i+2)%3;
                var u = Axis(i);
                var v = Axis(j);
                var w = Axis(k) * h[k];
                for (int a = -1; a <= 1; a+=2)
                {
                    var p = centre + a*u*half[i];
                    var side = v*h[j];
                    s.Face(a*u, p-side-w, p+side-w, p+side+w, p-side+w);
                    if (b <= 0) continue;
                    for (int c = -1; c <= 1; c+=2)
                    {
                        var edge = centre + a*u*h[i] + c*side;
                        var m = edge + a*u*b;
                        var n = edge + c*v*b;
                        s.Face(a*u + c*v, m-w, n-w, n+w, m+w);
                    }
                }
            }
            if (b <= 0) return;
            for (int i = 0; i < 8; ++i)
            {
                var dir = new Vector3((i&1)*2-1, (i&2)-1, (i&4)/2-1);
                var p = centre + q*Vector3.Scale(dir,h);
                s.Face(q*dir, p+Axis(0)*dir.x*b, p+Axis(1)*dir.y*b, p+Axis(2)*dir.z*b);
            }
        }

        sealed class Surface
        {
            readonly List<Vector3> vertices = new();
            readonly List<int> triangles = new();
            readonly List<Vector2> uv = new();

            public void Face(Vector3 outward, Vector3 a, Vector3 b, Vector3 c, Vector3? d = null)
            {
                var normal = Vector3.Cross(b-a,c-a);
                bool flip = Vector3.Dot(normal, outward) < 0;
                var axis = Mathf.Abs(normal.normalized.y) > .9f ? Vector3.forward : Vector3.up;
                var u = Vector3.Cross(axis, normal).normalized;
                int start = vertices.Count;
                void Put(Vector3 v)
                {
                    vertices.Add(v);
                    uv.Add(new Vector2(Vector3.Dot(u,v), Vector3.Dot(axis,v)) * .5f);
                }
                Put(a); Put(b); Put(c);
                triangles.Add(start); triangles.Add(start + (flip ? 2 : 1)); triangles.Add(start + (flip ? 1 : 2));
                if (d.HasValue)
                {
                    Put(d.Value);
                    triangles.Add(start); triangles.Add(start + (flip ? 3 : 2)); triangles.Add(start + (flip ? 2 : 3));
                }
            }

            public Mesh Build()
            {
                var mesh = new Mesh { name = "Section infill", hideFlags = HideFlags.DontSave };
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
                return mesh;
            }
        }
    }
}
