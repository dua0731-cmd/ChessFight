using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush
{
    // R1080 12-17 (the user, sending the concept panel's outer wall: "갓돌도 해주고 아직 안닮았는데? 모서리 부분이랑 이런
    // 부분"): the panel's walls end in real stones - a coping of rounded cap stones along every open top edge, rounded
    // quoins up every open corner, big slabs on the tops - where the grey box shows a sharp box with a picture on it.
    //  - Laid over every box that FlagDrillYardDressing.Walls dresses in stone: one mesh per box (no collider: every
    //    collider and size stay the builder's), its stones rounded boxes (radius Round) with a worn wobble, each wearing
    //    one painted stone face of the atlas FDY_Stone_Albedo (wall_from_swatch.py, the cut blocks' middles, 4 x 2).
    //  - A stone is laid only where it shows: nothing of the grey box (any cube, dressed or covered) just above it or
    //    just outside its face, so a wall running on into another box, a floor at its top or a gate model's box keeps
    //    its plain face there.
    //  - Quoins sit on the wall picture's courses (1 m, world y), so their joints carry on the wall's bed joints.
    //  - The tops: FDY_Wall's _UseTop pair (FDY_WallTop_*, 1.6 m slabs) on an instance of the material.
    public sealed partial class FlagDrillYardDressing
    {
        public const string WallTopAlbedo = "FlagDrillYard/FDY_WallTop_Albedo";
        public const string WallTopNormal = "FlagDrillYard/FDY_WallTop_Normal";
        public const string StoneAtlas = "FlagDrillYard/FDY_Stone_Albedo";
        const int AtlasX = 4, AtlasY = 2;

        const float CapHigh = .22f;    // a cap stone stands this far above the wall's top
        const float CapLow = .45f;     // and reaches this far down its faces
        const float CapOver = .12f;    // and this far out past them
        const float CapDeep = .75f;    // into a thick wall from each open edge
        const float CapLength = 1.2f;  // average length (each one 0.7x .. 1.3x)
        const float Gap = .03f;        // between two stones
        const float Round = .15f;      // the arrises' radius
        const float Wobble = .014f;    // worn faces: how far the surface wanders in and out
        const float QuoinOut = .12f, QuoinLong = 1.05f, QuoinShort = .65f, Course = 1f;

        struct GreyBox
        {
            public Transform t;
            public Matrix4x4 toLocal;
            public Bounds bounds;
        }

        Material stoneMaterial;

        // Called by Walls() with the boxes it dressed; returns how many stones were laid.
        int Stones(List<MeshRenderer> walls)
        {
            if (walls.Count == 0) return 0;
            if (stoneMaterial == null)
            {
                var atlas = Resources.Load<Texture2D>(StoneAtlas);
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (atlas == null || shader == null) return 0;
                stoneMaterial = new Material(shader) { name = "FDY_WallStones" };
                stoneMaterial.SetTexture("_BaseMap", atlas);
                stoneMaterial.SetColor("_BaseColor", Color.white);
                stoneMaterial.SetFloat("_Smoothness", .12f);
            }
            var boxes = new List<GreyBox>();
            foreach (var f in GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.sharedMesh == null || !f.sharedMesh.name.StartsWith("Cube", System.StringComparison.Ordinal) || IsInModel(f.transform)) continue;
                var s = f.transform.lossyScale;
                if (Mathf.Abs(s.x) < .02f || Mathf.Abs(s.y) < .02f || Mathf.Abs(s.z) < .02f) continue;
                var b = new Bounds(f.transform.position, Vector3.zero);
                for (int i = 0; i < 8; i++)
                    b.Encapsulate(f.transform.TransformPoint(new Vector3((i & 1) - .5f, ((i >> 1) & 1) - .5f, ((i >> 2) & 1) - .5f)));
                boxes.Add(new GreyBox { t = f.transform, toLocal = f.transform.worldToLocalMatrix, bounds = b });
            }
            int n = 0;
            foreach (var r in walls) n += LayStones(r.transform, boxes);
            return n;
        }

        static bool Occupied(List<GreyBox> boxes, Transform self, Vector3 p)
        {
            foreach (var b in boxes)
            {
                if (b.t == self || !b.bounds.Contains(p)) continue;
                var l = b.toLocal.MultiplyPoint3x4(p);
                if (Mathf.Abs(l.x) < .499f && Mathf.Abs(l.y) < .499f && Mathf.Abs(l.z) < .499f) return true;
            }
            return false;
        }

        int LayStones(Transform t, List<GreyBox> boxes)
        {
            if (Vector3.Dot(t.up, Vector3.up) < .99f) return 0;   // a slanted box keeps its picture
            var s = t.lossyScale;
            var h = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z)) * .5f;
            var rot = Quaternion.LookRotation(t.forward, Vector3.up);
            var c = t.position;
            Vector3 W(float x, float y, float z) => c + rot * new Vector3(x, y, z);
            var rng = new System.Random(Mathf.RoundToInt(c.x * 73f) ^ Mathf.RoundToInt(c.z * 131f) ^ Mathf.RoundToInt(c.y * 17f));
            var mesh = new StoneMesh();

            // ---- the coping
            float low = Mathf.Min(CapLow, h.y * .8f);
            float y0 = h.y - low, y1 = h.y + CapHigh;
            bool Open(float x, float z, float ox, float oz) =>
                !Occupied(boxes, t, W(x, h.y + .08f, z)) && !Occupied(boxes, t, W(x + ox * (CapOver + .12f), h.y - low * .5f, z + oz * (CapOver + .12f)));
            bool alongX = h.x >= h.z;
            float thin = alongX ? h.z : h.x;
            if (thin * 2f < 2f * CapDeep + .3f)
            {
                // one row over the whole thickness
                float len = alongX ? h.x : h.z;
                bool endA = !Occupied(boxes, t, alongX ? W(-h.x - .15f, h.y - .1f, 0f) : W(0f, h.y - .1f, -h.z - .15f));
                bool endB = !Occupied(boxes, t, alongX ? W(h.x + .15f, h.y - .1f, 0f) : W(0f, h.y - .1f, h.z + .15f));
                foreach (var (a, b) in Split(rng, -len - (endA ? CapOver : 0f), len + (endB ? CapOver : 0f)))
                {
                    float m = (a + b) * .5f;
                    if (alongX ? Occupied(boxes, t, W(m, h.y + .08f, 0f)) : Occupied(boxes, t, W(0f, h.y + .08f, m))) continue;
                    if (alongX) mesh.Add(new Vector3(a, y0, -thin - CapOver), new Vector3(b, y1, thin + CapOver), rng);
                    else mesh.Add(new Vector3(-thin - CapOver, y0, a), new Vector3(thin + CapOver, y1, b), rng);
                }
            }
            else
            {
                // a row along each open edge: the rows along x run over the corners, those along z stop at them
                foreach (float sz in new[] { -1f, 1f })
                    foreach (var (a, b) in Split(rng, -h.x - CapOver, h.x + CapOver))
                    {
                        float m = Mathf.Clamp((a + b) * .5f, -h.x + .2f, h.x - .2f);
                        if (!Open(m, sz * h.z, 0f, sz)) continue;
                        float z0 = sz * (h.z - CapDeep), z1 = sz * (h.z + CapOver);
                        mesh.Add(new Vector3(a, y0, Mathf.Min(z0, z1)), new Vector3(b, y1, Mathf.Max(z0, z1)), rng);
                    }
                foreach (float sx in new[] { -1f, 1f })
                    foreach (var (a, b) in Split(rng, -h.z + CapDeep + Gap, h.z - CapDeep - Gap))
                    {
                        if (!Open(sx * h.x, (a + b) * .5f, sx, 0f)) continue;
                        float x0 = sx * (h.x - CapDeep), x1 = sx * (h.x + CapOver);
                        mesh.Add(new Vector3(Mathf.Min(x0, x1), y0, a), new Vector3(Mathf.Max(x0, x1), y1, b), rng);
                    }
            }

            // ---- the quoins, up every open corner of a wall of some size, on the picture's courses
            if (h.y * 2f >= 1.8f && h.x * 2f >= 1f && h.z * 2f >= 1f)
            {
                float bottom = c.y - h.y, capFoot = c.y + y0;
                foreach (float sx in new[] { -1f, 1f })
                    foreach (float sz in new[] { -1f, 1f })
                        for (int k = Mathf.FloorToInt(bottom / Course); k * Course < capFoot; k++)
                        {
                            float wy0 = Mathf.Max(bottom, k * Course), wy1 = Mathf.Min((k + 1) * Course, capFoot);
                            if (wy1 - wy0 < .3f) continue;
                            float ly = (wy0 + wy1) * .5f - c.y;
                            float cx = sx * h.x, cz = sz * h.z;
                            if (Occupied(boxes, t, W(cx + sx * .15f, ly, cz + sz * .15f)) || Occupied(boxes, t, W(cx + sx * .15f, ly, cz - sz * .3f))
                                || Occupied(boxes, t, W(cx - sx * .3f, ly, cz + sz * .15f))) continue;
                            bool odd = (k & 1) != 0;
                            float lx = Mathf.Min(odd ? QuoinShort : QuoinLong, h.x * 2f - .1f), lz = Mathf.Min(odd ? QuoinLong : QuoinShort, h.z * 2f - .1f);
                            float xa = cx - sx * lx, xb = cx + sx * QuoinOut, za = cz - sz * lz, zb = cz + sz * QuoinOut;
                            mesh.Add(new Vector3(Mathf.Min(xa, xb), wy0 - c.y + Gap * .5f, Mathf.Min(za, zb)),
                                     new Vector3(Mathf.Max(xa, xb), wy1 - c.y - Gap * .5f, Mathf.Max(za, zb)), rng);
                        }
            }

            if (mesh.Count == 0) return 0;
            var go = new GameObject(t.name + " stones (model)");
            go.transform.SetParent(transform, true);
            go.transform.SetPositionAndRotation(c, rot);
            go.transform.localScale = Vector3.one;
            go.AddComponent<MeshFilter>().sharedMesh = mesh.Build(t.name + " stones");
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = stoneMaterial;
            mr.shadowCastingMode = ShadowCastingMode.On;
            return mesh.Count;
        }

        // Lengths of about CapLength over from..to with a Gap between: (start, end) of each.
        static IEnumerable<(float, float)> Split(System.Random rng, float from, float to)
        {
            float len = to - from;
            if (len < .2f) yield break;
            int n = Mathf.Max(1, Mathf.RoundToInt(len / CapLength));
            var w = new float[n];
            float sum = 0f;
            for (int i = 0; i < n; i++) sum += w[i] = .7f + .6f * (float)rng.NextDouble();
            float at = from;
            for (int i = 0; i < n; i++)
            {
                float l = w[i] / sum * len;
                yield return (at + (i == 0 ? 0f : Gap * .5f), at + l - (i == n - 1 ? 0f : Gap * .5f));
                at += l;
            }
        }

        // Rounded boxes into one mesh: per face a 6 x 6 grid (two segments round each arris), the corners pulled onto
        // spheres of radius Round, a slow wobble along the normal, and one atlas cell's stone face on its UVs.
        sealed class StoneMesh
        {
            readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int> tri = new List<int>();
            public int Count;

            public void Add(Vector3 min, Vector3 max, System.Random rng)
            {
                var c = (min + max) * .5f;
                var h = (max - min) * .5f;
                float r = Mathf.Min(Round, .45f * Mathf.Min(h.x, Mathf.Min(h.y, h.z)));
                if (r < .01f) return;
                int cell = rng.Next(AtlasX * AtlasY);
                float seed = (float)rng.NextDouble() * 100f;
                bool flipU = rng.Next(2) == 0;
                var inner = h - Vector3.one * r;
                for (int axis = 0; axis < 3; axis++)
                    for (int side = -1; side <= 1; side += 2)
                    {
                        int b = (axis + 1) % 3, d = (axis + 2) % 3;
                        float[] vb = Vals(h[b], r), vd = Vals(h[d], r);
                        int start = v.Count;
                        var faceN = Vector3.zero;
                        faceN[axis] = side;
                        float span = 2f * Mathf.Max(h[b], h[d]);
                        for (int i = 0; i < 6; i++)
                            for (int j = 0; j < 6; j++)
                            {
                                var p = Vector3.zero;
                                p[axis] = side * h[axis];
                                p[b] = vb[i];
                                p[d] = vd[j];
                                var q = new Vector3(Mathf.Clamp(p.x, -inner.x, inner.x), Mathf.Clamp(p.y, -inner.y, inner.y), Mathf.Clamp(p.z, -inner.z, inner.z));
                                var off = p - q;
                                var nn = off.sqrMagnitude > 1e-10f ? off.normalized : faceN;
                                var pos = off.sqrMagnitude > 1e-10f ? q + nn * r : p;
                                float wob = Mathf.Sin(pos.x * 4.1f + seed) * Mathf.Sin(pos.y * 5.3f + seed * 1.7f) * Mathf.Sin(pos.z * 3.7f + seed * .6f);
                                v.Add(c + pos + nn * (wob * Wobble));
                                n.Add(nn);
                                float u = (p[b] + h[b]) / span, w = (p[d] + h[d]) / span;
                                if (flipU) u = 1f - u;
                                uv.Add(new Vector2(((cell % AtlasX) + .04f + .92f * u) / AtlasX, ((cell / AtlasX) + .04f + .92f * w) / AtlasY));
                            }
                        // wind each face so it looks out (Unity's front faces turn clockwise as seen from outside: with
                        // e1 x e2 along the face normal that is 00 -> 10 -> 11)
                        var e1 = Vector3.zero; e1[b] = 1f;
                        var e2 = Vector3.zero; e2[d] = 1f;
                        bool along = Vector3.Dot(Vector3.Cross(e1, e2), faceN) > 0f;
                        for (int i = 0; i < 5; i++)
                            for (int j = 0; j < 5; j++)
                            {
                                int a00 = start + i * 6 + j, a10 = a00 + 6, a01 = a00 + 1, a11 = a10 + 1;
                                if (along) { tri.Add(a00); tri.Add(a10); tri.Add(a11); tri.Add(a00); tri.Add(a11); tri.Add(a01); }
                                else { tri.Add(a00); tri.Add(a11); tri.Add(a10); tri.Add(a00); tri.Add(a01); tri.Add(a11); }
                            }
                    }
                Count++;
            }

            static float[] Vals(float h, float r) => new[] { -h, -h + .45f * r, -h + r, h - r, h - .45f * r, h };

            public Mesh Build(string name)
            {
                var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                m.SetVertices(v);
                m.SetNormals(n);
                m.SetUVs(0, uv);
                m.SetTriangles(tri, 0);
                m.RecalculateBounds();
                return m;
            }
        }
    }
}
