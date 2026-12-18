using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush.Editor
{
    // R1072 12-16 (the user: "나이트 마구간 ... z-fighting 있는 곳 많아서 없게 고쳐"): the knight stables' copy of the portrait
    // gallery's scan (PortraitGalleryZFight, R1083 - read its notes there), called by KnightStablesValidation -ksZFight /
    // -ksZFix on the dressed section in Edit mode. One change: two triangles' boxes are compared with the plane's own gap as
    // slack (the gallery's 1 mm let two axis-aligned faces 1 - 4 mm apart go unseen - found by the flag drill yard's session
    // the same day). Results: zfight.txt / .csv, and with bake zfix.txt (KnightStablesDressing.ZFix reads it).
    public static class KnightStablesZFight
    {
        const float MinTri = .002f, MinOverlap = .0005f, Step = .008f, NormalCells = 60f, Layer = .003f;
        // two faces closer than this are one plane: 7 mm when finding what to push, 2 mm when checking what is drawn (the
        // pushes stand 3 mm apart)
        const float GapFind = .007f, GapCheck = .002f, GapAgain = .0025f;   // R1072: 7 mm when finding (a face pushed 3 mm must not come near one that was 4 - 7 mm off)
        static float Gap = GapFind;

        struct Tri
        {
            public Vector3 a, b, c, min, max;
            public Vector2 ua, ub, uc;
            public int r, mat, sub, index;
            public float area;
        }

        sealed class Pair
        {
            public int a, b, count;
            public float area, gap;
            public Vector3 sum;
            public Vector3 normal;
        }

        public static string Scan(Transform section, string folder, bool bake)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Gap = bake ? GapFind : GapCheck;
            var renderers = new List<Renderer>();
            var rIndex = new Dictionary<Renderer, int>();
            var pairs = new Dictionary<long, Pair>();
            var pushes = new Dictionary<(int r, int sub, int index), Vector3>();
            int tris0 = 0, fights = 0, alike = 0, stuck = 0;
            var stuckAt = new List<string>();
            for (int level = 0; level < 2; level++)
            {
                var tris = Collect(section, level, renderers, rIndex);
                tris0 += tris.Count;
                var edges = new List<(int, int)>();
                Fights(tris, renderers, edges, pairs, ref alike, section);
                fights += edges.Count;
                if (!bake) continue;
                Layers(tris, renderers, edges, pushes, ref stuck, stuckAt, section, false);
                // R1072 12-16: a face pushed 3 mm can come near another it was not near before (a floor's sand up to a
                // ring line, a ditch's lip): the pushes put in, the faces looked at again as drawn (2.5 mm), and those
                // pushed further - three rounds at most
                var applied = new Dictionary<(int, int, int), Vector3>();
                for (int round = 0; round < 3; round++)
                {
                    for (int i = 0; i < tris.Count; i++)
                    {
                        var t = tris[i];
                        var key = (t.r, t.sub, t.index);
                        if (!pushes.TryGetValue(key, out var total)) continue;
                        applied.TryGetValue(key, out var done);
                        var delta = renderers[t.r].transform.localToWorldMatrix.MultiplyVector(total - done);
                        if (delta.sqrMagnitude < 1e-12f) continue;
                        t.a += delta; t.b += delta; t.c += delta;
                        t.min = Vector3.Min(t.a, Vector3.Min(t.b, t.c));
                        t.max = Vector3.Max(t.a, Vector3.Max(t.b, t.c));
                        tris[i] = t;
                    }
                    // every triangle's push so far is in (a triangle can appear once per renderer: keyed per renderer)
                    foreach (var kv in pushes) applied[kv.Key] = kv.Value;
                    var again = new List<(int, int)>();
                    int alikeAgain = 0;
                    Gap = GapAgain;
                    Fights(tris, renderers, again, new Dictionary<long, Pair>(), ref alikeAgain, section);
                    Gap = GapFind;
                    if (again.Count == 0) break;
                    Layers(tris, renderers, again, pushes, ref stuck, stuckAt, section, true);
                }
            }

            var sorted = pairs.Values.OrderByDescending(p => p.area).ToList();
            var text = new StringBuilder();
            var csv = new StringBuilder("area_m2,count,gap_mm,x,y,z,nx,ny,nz,a,b\n");
            text.AppendLine("R1072 knight stables z-fighting scan (" + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + ", " +
                            (bake ? "without the pushes (-ksZFix)" : "as drawn, with the pushes") + ")");
            text.AppendLine("renderers " + renderers.Count + ", one plane within " + (Gap * 1000f).ToString("0", CultureInfo.InvariantCulture) + " mm, triangles " + tris0 + " (levels 0 and 1), fights " + fights + " in " + sorted.Count +
                            " pairs (" + alike + " more overlaps draw the same either way: not seen), " +
                            watch.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s");
            if (bake) text.AppendLine("pushes " + pushes.Count + " triangles; cannot push " + stuck + " (grey boxes / runtime meshes over each other)");
            foreach (var s in stuckAt.Distinct().Take(60)) text.AppendLine("  cannot: " + s);
            text.AppendLine("area m² | faces | gap mm | middle (section x y z) | normal | A | B");
            foreach (var p in sorted)
            {
                var mid = section.InverseTransformPoint(p.sum / Mathf.Max(p.area, 1e-6f));
                var n = section.InverseTransformDirection(p.normal);
                string A = PathOf(renderers[p.a].transform, section), B = PathOf(renderers[p.b].transform, section);
                text.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0,8:0.000} | {1,5} | {2,4:0.0} | ({3:0.00} {4:0.00} {5:0.00}) | ({6:0.0} {7:0.0} {8:0.0}) | {9} | {10}",
                    p.area, p.count, p.gap * 1000f, mid.x, mid.y, mid.z, n.x, n.y, n.z, A, p.a == p.b ? "(itself)" : B));
                csv.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0:0.0000},{1},{2:0.0},{3:0.00},{4:0.00},{5:0.00},{6:0.00},{7:0.00},{8:0.00},\"{9}\",\"{10}\"",
                    p.area, p.count, p.gap * 1000f, mid.x, mid.y, mid.z, n.x, n.y, n.z, A, B));
            }
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "zfight.txt"), text.ToString());
            File.WriteAllText(Path.Combine(folder, "zfight.csv"), csv.ToString());
            string result = "z-fighting: " + sorted.Count + " pairs, " + sorted.Sum(p => p.area).ToString("0.0", CultureInfo.InvariantCulture) + " m² (zfight.txt)";
            if (bake) result += "; " + WriteFix(renderers, pushes, Path.Combine(folder, "zfix.txt"));
            return result;
        }

        static List<Tri> Collect(Transform section, int level, List<Renderer> renderers, Dictionary<Renderer, int> rIndex)
        {
            var inLod = new HashSet<Renderer>();
            var here = new HashSet<Renderer>();
            foreach (var g in section.GetComponentsInChildren<LODGroup>(true))
            {
                if (!g.enabled) continue;
                var lods = g.GetLODs();
                int at = Mathf.Min(level, lods.Length - 1);
                for (int i = 0; i < lods.Length; i++)
                    foreach (var r in lods[i].renderers)
                    {
                        if (r == null) continue;
                        inLod.Add(r);
                        if (i == at) here.Add(r);
                    }
            }
            var tris = new List<Tri>();
            foreach (var r in section.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (!r.enabled || r.forceRenderingOff || r.shadowCastingMode == ShadowCastingMode.ShadowsOnly) continue;
                // PortraitGalleryWarnLook's rim: the same mesh, its shader puts it a hair out along the normals
                if (r.name.EndsWith("(warning rim)", StringComparison.Ordinal)) continue;
                if (inLod.Contains(r) && !here.Contains(r)) continue;
                if (!r.TryGetComponent<MeshFilter>(out var mf) || mf.sharedMesh == null) continue;
                var mesh = mf.sharedMesh;
                // R1072 · R1080 12-18: a shape a shader builds from a buffer is not where its vertex memory says (the stables'
                // straw strands and flume water, the splashes: four half floats nobody wrote - R1118's camera walls); left out
                // as CameraShells does, or its stray triangles slow the scan to a crawl and may meet a model's face
                if (mesh.GetVertexAttributeFormat(VertexAttribute.Position) != VertexAttributeFormat.Float32
                    || mesh.GetVertexAttributeDimension(VertexAttribute.Position) != 3) continue;
                Vector3[] v;
                Vector2[] uv;
                try { v = mesh.vertices; uv = mesh.uv; } catch { continue; }
                if (uv == null || uv.Length != v.Length) uv = new Vector2[v.Length];
                if (!rIndex.TryGetValue(r, out int index))
                {
                    index = renderers.Count;
                    renderers.Add(r);
                    rIndex[r] = index;
                }
                var m = r.transform.localToWorldMatrix;
                var w = new Vector3[v.Length];
                for (int i = 0; i < v.Length; i++) w[i] = m.MultiplyPoint3x4(v[i]);
                var mats = r.sharedMaterials;
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    if (mesh.GetTopology(s) != MeshTopology.Triangles) continue;
                    var mat = s < mats.Length ? mats[s] : null;
                    if (mat == null) continue;
                    bool both = mat.HasProperty("_Cull") && Mathf.Approximately(mat.GetFloat("_Cull"), 0f);
                    int id = mat.GetInstanceID();
                    var t = mesh.GetTriangles(s);
                    for (int i = 0; i + 2 < t.Length; i += 3)
                    {
                        Vector3 a = w[t[i]], b = w[t[i + 1]], c = w[t[i + 2]];
                        float area = Vector3.Cross(b - a, c - a).magnitude * .5f;
                        if (area < MinTri) continue;
                        tris.Add(Make(a, b, c, uv[t[i]], uv[t[i + 1]], uv[t[i + 2]], index, id, s, i / 3, area));
                        if (both) tris.Add(Make(a, c, b, uv[t[i]], uv[t[i + 2]], uv[t[i + 1]], index, id, s, i / 3, area));
                    }
                }
            }
            return tris;
        }

        static void Fights(List<Tri> tris, List<Renderer> renderers, List<(int, int)> edges, Dictionary<long, Pair> pairs, ref int alike, Transform section)
        {
            var groups = new Dictionary<long, List<int>>();
            var keyOf = new long[tris.Count];
            for (int i = 0; i < tris.Count; i++)
            {
                var t = tris[i];
                var n = Normal(t);
                long k = Key(n, Vector3.Dot(n, t.a));
                keyOf[i] = k;
                if (!groups.TryGetValue(k, out var list)) groups[k] = list = new List<int>();
                list.Add(i);
            }
            foreach (var kv in groups)
            {
                var list = new List<int>(kv.Value);
                if (groups.TryGetValue(kv.Key + 1, out var next)) list.AddRange(next);
                if (list.Count < 2) continue;
                var n0 = Normal(tris[list[0]]);
                int axis = Mathf.Abs(n0.x) <= Mathf.Abs(n0.y) && Mathf.Abs(n0.x) <= Mathf.Abs(n0.z) ? 0 : Mathf.Abs(n0.y) <= Mathf.Abs(n0.z) ? 1 : 2;
                list.Sort((p, q) => tris[p].min[axis].CompareTo(tris[q].min[axis]));
                Vector3 u = Vector3.Cross(n0, Mathf.Abs(n0.y) < .9f ? Vector3.up : Vector3.right).normalized, vv = Vector3.Cross(n0, u);
                for (int i = 0; i < list.Count; i++)
                {
                    var ti = tris[list[i]];
                    bool iHere = keyOf[list[i]] == kv.Key;
                    for (int j = i + 1; j < list.Count; j++)
                    {
                        var tj = tris[list[j]];
                        if (tj.min[axis] > ti.max[axis] + Gap + .001f) break;
                        if (!iHere && keyOf[list[j]] != kv.Key) continue;
                        float slack = Gap + .001f;   // R1072: the plane's gap, not 1 mm (two walls 1 - 4 mm apart overlap no box)
                        if (tj.min.x > ti.max.x + slack || tj.max.x < ti.min.x - slack || tj.min.y > ti.max.y + slack || tj.max.y < ti.min.y - slack ||
                            tj.min.z > ti.max.z + slack || tj.max.z < ti.min.z - slack) continue;
                        if (ti.r == tj.r && ti.sub == tj.sub && ti.index == tj.index) continue;
                        var ni = Normal(ti);
                        var nj = Normal(tj);
                        if (Vector3.Dot(ni, nj) < .9995f) continue;
                        float gap = Mathf.Max(Mathf.Abs(Vector3.Dot(ni, tj.a - ti.a)), Mathf.Abs(Vector3.Dot(ni, tj.b - ti.a)), Mathf.Abs(Vector3.Dot(ni, tj.c - ti.a)));
                        gap = Mathf.Max(gap, Mathf.Abs(Vector3.Dot(nj, ti.a - tj.a)), Mathf.Abs(Vector3.Dot(nj, ti.b - tj.a)), Mathf.Abs(Vector3.Dot(nj, ti.c - tj.a)));
                        if (gap > Gap) continue;
                        float area = Overlap(ti, tj, u, vv, out var mid);
                        if (area < MinOverlap) continue;
                        if (Same(ti, tj, mid, renderers)) { alike++; continue; }
                        edges.Add((list[i], list[j]));
                        int ra = Mathf.Min(ti.r, tj.r), rb = Mathf.Max(ti.r, tj.r);
                        long pk = (((long)ra * 4099L + rb) * 1000003L) ^ kv.Key;
                        if (!pairs.TryGetValue(pk, out var p)) pairs[pk] = p = new Pair { a = ra, b = rb, normal = ni };
                        p.count++;
                        p.area += area;
                        p.sum += mid * area;
                        p.gap = Mathf.Max(p.gap, gap);
                    }
                }
            }
        }

        // The layers (see the top): pushes, in each renderer's mesh's own frame, kept as the longest asked of a triangle.
        static void Layers(List<Tri> tris, List<Renderer> renderers, List<(int, int)> edges, Dictionary<(int, int, int), Vector3> pushes,
                           ref int stuck, List<string> stuckAt, Transform section, bool add)
        {
            var near = new Dictionary<int, List<int>>();
            foreach (var (a, b) in edges)
            {
                if (!near.TryGetValue(a, out var la)) near[a] = la = new List<int>();
                if (!near.TryGetValue(b, out var lb)) near[b] = lb = new List<int>();
                la.Add(b);
                lb.Add(a);
            }
            var fixable = new Dictionary<int, bool>();
            bool Fixable(int r)
            {
                if (fixable.TryGetValue(r, out bool f)) return f;
                var mf = renderers[r].GetComponent<MeshFilter>();
                var path = mf != null && mf.sharedMesh != null ? AssetDatabase.GetAssetPath(mf.sharedMesh) : "";
                f = path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase);
                fixable[r] = f;
                return f;
            }
            var seen = new HashSet<int>();
            foreach (var start in near.Keys)
            {
                if (!seen.Add(start)) continue;
                var group = new List<int> { start };
                for (int i = 0; i < group.Count; i++)
                    foreach (var x in near[group[i]])
                        if (seen.Add(x)) group.Add(x);
                // what cannot move first, then the largest
                group.Sort((p, q) =>
                {
                    int f = Fixable(tris[p].r).CompareTo(Fixable(tris[q].r));
                    return f != 0 ? f : tris[q].area.CompareTo(tris[p].area);
                });
                var layer = new Dictionary<int, int>();
                var at = new Dictionary<int, float>();   // R1072: where each one ends up along the normal
                var n = Normal(tris[group[0]]);
                float d0 = Vector3.Dot(n, Centre(tris[group[0]]));
                foreach (var t in group)
                {
                    int k = 0;
                    var taken = new HashSet<int>();
                    foreach (var x in near[t]) if (layer.TryGetValue(x, out int lx)) taken.Add(lx);
                    while (taken.Contains(k)) k++;
                    layer[t] = k;
                    var tri = tris[t];
                    float now = Vector3.Dot(n, Centre(tri)) - d0, want = now;
                    // R1072 12-16: in the group's order each one stays where it is if it is already a layer clear of every
                    // neighbour placed before it, else stands a layer in front of the foremost of them (the gallery's
                    // k x 3 mm from the group's first left pairs 2 mm apart where a neighbour stood off its layer's place)
                    // 12-16: one already behind every neighbour it is too near (the ring's sand 2 mm under its landing pads)
                    // goes a layer behind them instead - the one meant to show on top stays on top
                    bool clear = true, behind = true;
                    float front = float.MinValue, back = float.MaxValue;
                    foreach (var x in near[t])
                        if (at.TryGetValue(x, out float ax))
                        {
                            front = Mathf.Max(front, ax);
                            if (Mathf.Abs(now - ax) >= Layer - .0002f) continue;
                            clear = false;
                            back = Mathf.Min(back, ax);
                            if (now > ax - .0005f) behind = false;
                        }
                    if (!clear) want = behind ? back - Layer : front + Layer;
                    at[t] = want;
                    if (Mathf.Abs(want - now) <= .0002f) continue;
                    if (!Fixable(tri.r))
                    {
                        at[t] = now;   // it stays: the next ones clear it where it is
                        stuck++;
                        stuckAt.Add(PathOf(renderers[tri.r].transform, section) + " at " + section.InverseTransformPoint(Centre(tri)).ToString("F2"));
                        continue;
                    }
                    var world = Normal(tri) * (want - now);
                    var local = renderers[tri.r].transform.worldToLocalMatrix.MultiplyVector(world);
                    var key = (tri.r, tri.sub, tri.index);
                    if (add) pushes[key] = pushes.TryGetValue(key, out var was) ? was + local : local;   // a further push, from where it is now
                    else if (!pushes.TryGetValue(key, out var had) || had.sqrMagnitude < local.sqrMagnitude) pushes[key] = local;
                }
            }
        }

        // zfix.txt: "M <mesh key>" then "T <submesh> <triangle> <x> <y> <z>" (the push in the mesh's frame); a mesh drawn by
        // several renderers is pushed once (the first renderer's pushes).
        static string WriteFix(List<Renderer> renderers, Dictionary<(int r, int sub, int index), Vector3> pushes, string path)
        {
            // R1072: a mesh drawn by several renderers (the banners along a wall, each over other stones) takes every one's
            // pushes, the longest for a triangle (the gallery kept the first renderer's only)
            var byMesh = new Dictionary<Mesh, List<((int r, int sub, int index) key, Vector3 v)>>();
            var longest = new Dictionary<(Mesh, int, int), Vector3>();
            foreach (var kv in pushes)
            {
                var mesh = renderers[kv.Key.r].GetComponent<MeshFilter>().sharedMesh;
                var k = (mesh, kv.Key.sub, kv.Key.index);
                if (!longest.TryGetValue(k, out var had) || had.sqrMagnitude < kv.Value.sqrMagnitude) longest[k] = kv.Value;
            }
            foreach (var kv in longest)
            {
                var mesh = kv.Key.Item1;
                if (!byMesh.TryGetValue(mesh, out var list)) byMesh[mesh] = list = new List<((int, int, int), Vector3)>();
                list.Add(((0, kv.Key.Item2, kv.Key.Item3), kv.Value));
            }
            var text = new StringBuilder("# R1072 12-16 knight stables z-fighting pushes (KnightStablesZFight -ksZFix; read by KnightStablesDressing.ZFix)\n");
            int count = 0;
            foreach (var kv in byMesh.OrderBy(k => k.Key.name, StringComparer.Ordinal))
            {
                text.Append("M ").Append(PortraitGalleryDressing.ZFixKey(kv.Key)).Append('\n');
                foreach (var (key, v) in kv.Value.OrderBy(x => x.key.sub).ThenBy(x => x.key.index))
                {
                    text.Append(string.Format(CultureInfo.InvariantCulture, "T {0} {1} {2:G6} {3:G6} {4:G6}\n", key.sub, key.index, v.x, v.y, v.z));
                    count++;
                }
            }
            File.WriteAllText(path, text.ToString());
            return "zfix.txt: " + byMesh.Count + " meshes, " + count + " triangles";
        }

        static Tri Make(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc, int r, int mat, int sub, int index, float area) =>
            new Tri { a = a, b = b, c = c, ua = ua, ub = ub, uc = uc, r = r, mat = mat, sub = sub, index = index, area = area,
                      min = Vector3.Min(a, Vector3.Min(b, c)), max = Vector3.Max(a, Vector3.Max(b, c)) };

        static Vector3 Normal(Tri t) => Vector3.Cross(t.b - t.a, t.c - t.a).normalized;

        static Vector3 Centre(Tri t) => (t.a + t.b + t.c) / 3f;

        // Would the two draw the same there (same material, the same per-renderer colour, and the same texture point or no
        // texture: the grey boxes' flat colours)? Then the fight cannot be seen.
        static readonly Dictionary<int, bool> textured = new Dictionary<int, bool>();
        static readonly MaterialPropertyBlock block = new MaterialPropertyBlock();

        static bool Same(Tri p, Tri q, Vector3 at, List<Renderer> renderers)
        {
            if (p.mat != q.mat) return false;
            if (p.r != q.r && BlockColour(renderers[p.r]) != BlockColour(renderers[q.r])) return false;
            if (!textured.TryGetValue(p.mat, out bool tex))
            {
                var m = EditorUtility.InstanceIDToObject(p.mat) as Material;
                tex = m == null || m.GetTexturePropertyNames().Any(n => m.GetTexture(n) != null);
                textured[p.mat] = tex;
            }
            return !tex || (UvAt(p, at) - UvAt(q, at)).sqrMagnitude < 1e-5f;
        }

        static Color BlockColour(Renderer r)
        {
            if (!r.HasPropertyBlock()) return Color.clear;
            r.GetPropertyBlock(block);
            var c = block.GetColor("_BaseColor");
            return c == Color.clear ? block.GetColor("_Color") : c;
        }

        static Vector2 UvAt(Tri t, Vector3 x)
        {
            Vector3 v0 = t.b - t.a, v1 = t.c - t.a, v2 = x - t.a;
            float d00 = Vector3.Dot(v0, v0), d01 = Vector3.Dot(v0, v1), d11 = Vector3.Dot(v1, v1), d20 = Vector3.Dot(v2, v0), d21 = Vector3.Dot(v2, v1);
            float den = d00 * d11 - d01 * d01;
            if (Mathf.Abs(den) < 1e-12f) return t.ua;
            float b1 = (d11 * d20 - d01 * d21) / den, b2 = (d00 * d21 - d01 * d20) / den;
            return t.ua * (1f - b1 - b2) + t.ub * b1 + t.uc * b2;
        }

        static long Key(Vector3 n, float d)
        {
            long x = Mathf.RoundToInt(n.x * NormalCells) + 128, y = Mathf.RoundToInt(n.y * NormalCells) + 128, z = Mathf.RoundToInt(n.z * NormalCells) + 128;
            long s = Mathf.FloorToInt(d / Step) + (1L << 23);
            return (((x << 8 | y) << 8 | z) << 25) | s;
        }

        // The area two triangles share on the plane (u, v): one clipped by the other's three edges.
        static float Overlap(Tri p, Tri q, Vector3 u, Vector3 v, out Vector3 mid)
        {
            Vector2 P(Vector3 x) => new Vector2(Vector3.Dot(x, u), Vector3.Dot(x, v));
            var poly = new List<Vector2> { P(p.a), P(p.b), P(p.c) };
            Vector2[] clip = { P(q.a), P(q.b), P(q.c) };
            if (Cross(clip[1] - clip[0], clip[2] - clip[0]) < 0f) Array.Reverse(clip);
            if (Cross(poly[1] - poly[0], poly[2] - poly[0]) < 0f) poly.Reverse();
            for (int e = 0; e < 3 && poly.Count > 0; e++)
            {
                Vector2 a = clip[e], b = clip[(e + 1) % 3];
                var output = new List<Vector2>();
                for (int i = 0; i < poly.Count; i++)
                {
                    Vector2 cur = poly[i], prev = poly[(i + poly.Count - 1) % poly.Count];
                    bool cIn = Cross(b - a, cur - a) >= 0f, pIn = Cross(b - a, prev - a) >= 0f;
                    if (cIn)
                    {
                        if (!pIn) output.Add(Cut(prev, cur, a, b));
                        output.Add(cur);
                    }
                    else if (pIn) output.Add(Cut(prev, cur, a, b));
                }
                poly = output;
            }
            mid = Centre(p);
            if (poly.Count < 3) return 0f;
            float area = 0f;
            Vector2 c2 = Vector2.zero;
            for (int i = 0; i < poly.Count; i++)
            {
                area += Cross(poly[i], poly[(i + 1) % poly.Count]);
                c2 += poly[i];
            }
            c2 /= poly.Count;
            var w = Vector3.Cross(u, v);
            mid = u * c2.x + v * c2.y + w * Vector3.Dot(p.a, w);
            return Mathf.Abs(area) * .5f;
        }

        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        static Vector2 Cut(Vector2 p, Vector2 q, Vector2 a, Vector2 b)
        {
            float den = Cross(b - a, q - p);
            if (Mathf.Abs(den) < 1e-9f) return p;
            float t = Cross(b - a, a - p) / den;
            return p + (q - p) * t;
        }

        static string PathOf(Transform t, Transform root)
        {
            var parts = new List<string>();
            for (var x = t; x != null && x != root; x = x.parent) parts.Add(x.name);
            parts.Reverse();
            if (parts.Count > 4) parts = parts.Skip(parts.Count - 4).ToList();
            return string.Join("/", parts);
        }
    }
}
