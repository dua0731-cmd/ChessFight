using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using SH = ChessFight.Network.StairHallEasyRules;

namespace ChessFight.PawnRush
{
    // R1058 (the grand stair hall's easy way, beat 4 - HallRelief): a small stone that comes up into a gap of the floating
    // stones once the way opens. Cut to the gap (StairHallEasyRules.Between: its ends the two stones' facing edges, a
    // little past them, its top halfway between theirs - 0.094 m from either), a marble top in a gold rim, half a
    // floating stone thick. It rises from StoneDeep under its place on the obstacle clock and is stood on only once it is
    // there (a convex collider of its own shape, CourseFloor, unclimbable sides).
    public sealed class HallSteppingStone : MonoBehaviour
    {
        double from;
        float top;
        Transform look;
        MeshCollider floor;

        public static HallSteppingStone Make(Transform parent, string name, SH.Quad quad, double from, Material marble, Material rim)
        {
            // Its own frame at the middle of its top, so its corners are small numbers.
            double cx = 0.0, cz = 0.0;
            for (int i = 0; i < 4; i++)
            {
                quad.Corner(i, out double x, out double z);
                cx += x * .25;
                cz += z * .25;
            }
            var outline = new Vector2[4];
            for (int i = 0; i < 4; i++)
            {
                quad.Corner(i, out double x, out double z);
                outline[i] = new Vector2((float)(x - cx), (float)(z - cz));
            }
            outline = Anticlockwise(outline);

            var go = new GameObject(name);
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3((float)cx, 0f, (float)cz);
            var self = go.AddComponent<HallSteppingStone>();
            self.from = from;
            self.top = (float)quad.Top;

            var mesh = Prism(outline, SH.StoneThick, 2f);
            var drawn = new GameObject("Stone");
            drawn.transform.SetParent(go.transform, false);
            drawn.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = drawn.AddComponent<MeshRenderer>();
            r.sharedMaterials = new[] { marble, rim };
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            self.look = drawn.transform;

            var stand = new GameObject("Stone floor");
            stand.transform.SetParent(go.transform, false);
            stand.transform.localPosition = new Vector3(0f, self.top, 0f);
            self.floor = stand.AddComponent<MeshCollider>();
            self.floor.sharedMesh = mesh;
            self.floor.convex = true;
            self.floor.enabled = false;
            stand.AddComponent<CourseFloor>();
            stand.AddComponent<NoClimbSurface>();

            self.Pose(0f);
            go.SetActive(true);
            return self;
        }

        void Update()
        {
            float t = (float)(ObstacleClock.Now - from);
            Pose(t);
            if (t < SH.StoneRiseAt + SH.StoneRiseSeconds) return;
            floor.enabled = true;
            enabled = false;
        }

        // Where it is `t` seconds after the way opened.
        void Pose(float t)
        {
            float rise = (float)SH.Smooth((t - SH.StoneRiseAt) / SH.StoneRiseSeconds);
            look.localPosition = new Vector3(0f, top - SH.StoneDeep * (1f - rise), 0f);
        }

        static float Area(Vector2[] p)
        {
            float a = 0f;
            for (int i = 0, j = p.Length - 1; i < p.Length; j = i++) a += p[j].x * p[i].y - p[i].x * p[j].y;
            return a * .5f;
        }

        // The outline anticlockwise seen from above (x, z), its first corner kept first (Prism fans out from it).
        public static Vector2[] Anticlockwise(Vector2[] p)
        {
            if (Area(p) >= 0f) return p;
            var turned = new Vector2[p.Length];
            for (int i = 0; i < p.Length; i++) turned[i] = p[(p.Length - i) % p.Length];
            return turned;
        }

        // A slab of the outline's shape (anticlockwise seen from above, convex or seen whole from its first corner): its
        // top at y 0, `thick` deep. Submesh 0 the top (UVs: metres / tile), 1 the sides and the bottom, 2 the sides that
        // `inner` picks (from a corner to the next), if it is given.
        public static Mesh Prism(Vector2[] outline, float thick, float tile, System.Func<Vector2, Vector2, bool> inner = null)
        {
            int n = outline.Length;
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var topFaces = new List<int>();
            var sideFaces = new List<int>();
            var innerFaces = new List<int>();
            for (int i = 0; i < n; i++)
            {
                v.Add(new Vector3(outline[i].x, 0f, outline[i].y));
                uv.Add(outline[i] / tile);
            }
            // Seen from above the outline runs anticlockwise; Unity's front faces wind clockwise seen from their front.
            for (int i = 1; i + 1 < n; i++) { topFaces.Add(0); topFaces.Add(i + 1); topFaces.Add(i); }
            int bottom = v.Count;
            for (int i = 0; i < n; i++)
            {
                v.Add(new Vector3(outline[i].x, -thick, outline[i].y));
                uv.Add(outline[i] / tile);
            }
            for (int i = 1; i + 1 < n; i++) { sideFaces.Add(bottom); sideFaces.Add(bottom + i); sideFaces.Add(bottom + i + 1); }
            float run = 0f;
            for (int i = 0; i < n; i++)
            {
                var a = outline[i];
                var b = outline[(i + 1) % n];
                float length = Vector2.Distance(a, b);
                if (length < 1e-4f) continue;
                int k = v.Count;
                v.Add(new Vector3(a.x, 0f, a.y)); uv.Add(new Vector2(run, 0f));
                v.Add(new Vector3(b.x, 0f, b.y)); uv.Add(new Vector2(run + length, 0f));
                v.Add(new Vector3(b.x, -thick, b.y)); uv.Add(new Vector2(run + length, -thick));
                v.Add(new Vector3(a.x, -thick, a.y)); uv.Add(new Vector2(run, -thick));
                run += length;
                // Outward is to the right of a -> b (anticlockwise outline): the quad wound clockwise seen from outside.
                var into = inner != null && inner(a, b) ? innerFaces : sideFaces;
                into.Add(k); into.Add(k + 1); into.Add(k + 2);
                into.Add(k); into.Add(k + 2); into.Add(k + 3);
            }
            var mesh = new Mesh { name = "Relief stepping stone" };
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = inner != null ? 3 : 2;
            mesh.SetTriangles(topFaces, 0);
            mesh.SetTriangles(sideFaces, 1);
            if (inner != null) mesh.SetTriangles(innerFaces, 2);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
