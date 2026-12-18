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
    // R1097 12-16 (the user: "왕국 주방 z-fighting 있는 곳 많아서 없게 고쳐"): where two drawn faces of the royal kitchen lie
    // in one plane, facing the same way, over each other, and draw differently there (another material or another texture
    // point) - the depth test cannot tell them apart and they flicker as the camera moves. The portrait gallery's scan
    // (PortraitGalleryZFight, R1083 the same day) for this map, called by RoyalKitchenPlayShots after its pictures in the same
    // Play Mode batch on the project copy, so the dressing is all there (models, the grey boxes still drawing, the far LOD
    // halves, the cooks' props, the staging's meshes).
    //   -rkZFight: the scan, as the game draws it (with RoyalKitchenDressing.ZFix's pushes) - zfight.txt / .csv;
    //   -rkZFix:   the same without the pushes, and from it the pushes themselves - zfix.txt, copied by
    //              Tools/Run-RoyalKitchen.ps1 to Assets/Resources/RoyalKitchen/zfix.txt (RoyalKitchenDressing.ZFix reads it).
    // The kitchen's devices move (drums, pump, cleavers, boards, pans, roasts), so the scan is taken at several clock times
    // (Times; RoyalKitchenPlayShots holds the clock at each and waits a few frames) and the fights of all are put together.
    // The scan, at each time:
    //   - every mesh renderer drawn at a level: enabled, not forced off, in its LOD group's level (0, then 1: the near parts
    //     and the far halves apart; a part with no level 1 in both); skinned cooks are left out (they move by bones);
    //   - not the staging's overlays (RoyalKitchenFx "RK fx ...": the fire volumes drawn over everything, the cleavers' glint
    //     - the steel's own mesh drawn again, added on top - and the knife shadows with their depth offset) and not the
    //     warning rims (PortraitGalleryWarnLook);
    //   - its triangles in the world, 20 cm² and up; a two-sided material's (Cull Off) both ways;
    //   - grouped by plane (the normal to about 1°, the offset in 4 mm steps, with the next step), swept along one axis;
    //     two truly in one plane (normals within 1.8°, every corner within 4 mm of the other's plane - 2 mm in the check
    //     as drawn, the pushes being 3 mm) that overlap by 5 cm² or more and draw differently there make a fight.
    // The pushes: the triangles that fight, in groups that touch, from the grey boxes and runtime meshes (which cannot
    // move) and then the largest down: each one stands 3 mm in front of every one it fights that is already placed (or
    // where it is, if that is further out). A pushed triangle gets its own corners (its neighbours stay).
    public static class RoyalKitchenZFight
    {
        // the clock times the scan is taken at: rest, drums and boards mid-way, a pan tossed, a cleaver down, the pump up
        public static readonly double[] Times = { .5, 3.0, 6.5, 9.15 };

        const float MinTri = .002f, MinOverlap = .0005f, Step = .008f, NormalCells = 60f, Layer = .003f;
        // two faces closer than this are one plane: 4 mm when finding what to push, 2 mm when checking what is drawn (the
        // pushes stand 3 mm apart). When finding what to push, faces up to GapNear apart are neighbours too (not reported
        // as fights): a face pushed 3 mm must not come to rest on one that stood 4 - 7 mm out (12-16: the dresser's face met
        // the plate racks' that way). The plane groups' Step is at least that, so a neighbour is in the next group at most.
        const float GapFind = .004f, GapCheck = .002f, GapNear = .007f;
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
            public string times = "";
            public string sample;   // one fight's triangles (submesh/index of A and of B), to look one up
        }

        // what one run gathers over its passes
        static readonly List<Renderer> renderers = new List<Renderer>();
        static readonly Dictionary<Renderer, int> rIndex = new Dictionary<Renderer, int>();
        static readonly Dictionary<long, Pair> pairs = new Dictionary<long, Pair>();
        static readonly Dictionary<long, Pair> passPairs = new Dictionary<long, Pair>();
        static readonly Dictionary<(int r, int sub, int index), Vector3> pushes = new Dictionary<(int r, int sub, int index), Vector3>();
        static readonly List<string> stuckAt = new List<string>();
        static readonly List<string> passes = new List<string>();
        static int tris0, fights, alike, stuck;
        static bool bake;
        static System.Diagnostics.Stopwatch watch;

        public static void Begin(bool withBake)
        {
            bake = withBake;
            Gap = bake ? GapFind : GapCheck;
            renderers.Clear(); rIndex.Clear(); pairs.Clear(); pushes.Clear(); stuckAt.Clear(); passes.Clear();
            decided.Clear();
            settled = 0;
            textured.Clear();
            tris0 = fights = alike = stuck = 0;
            watch = System.Diagnostics.Stopwatch.StartNew();
        }

        // One pass at the clock time the caller holds: everything drawn under `root`, places told in `section`'s frame.
        public static void Pass(Transform root, Transform section, double time)
        {
            int before = pairs.Count, fightsBefore = fights;
            passPairs.Clear();
            for (int level = 0; level < 2; level++)
            {
                var tris = Collect(root, level);
                tris0 += tris.Count;
                var edges = new List<(int, int)>();
                Fights(tris, edges);
                if (bake)
                {
                    Layers(tris, edges, section);
                    Settle(tris, section);
                }
            }
            string at = " " + time.ToString("0.##", CultureInfo.InvariantCulture);
            foreach (var kv in passPairs)
            {
                var p = kv.Value;
                p.times = at;
                if (pairs.TryGetValue(kv.Key, out var had))
                {
                    p.times = had.times + at;
                    if (had.area >= p.area) { had.times = p.times; continue; }
                }
                pairs[kv.Key] = p;
            }
            passes.Add("clock " + time.ToString("0.##", CultureInfo.InvariantCulture) + " s: " + (fights - fightsBefore) + " fights, " + (pairs.Count - before) + " new pairs");
        }

        public static string End(Transform section, string folder)
        {
            var sorted = pairs.Values.OrderByDescending(p => p.area).ToList();
            var text = new StringBuilder();
            var csv = new StringBuilder("area_m2,count,gap_mm,x,y,z,nx,ny,nz,a,b,times\n");
            text.AppendLine("R1097 royal kitchen z-fighting scan (" + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + ", " +
                            (bake ? "without the pushes (-rkZFix)" : "as drawn, with the pushes") + ")");
            text.AppendLine("renderers " + renderers.Count + ", one plane within " + (Gap * 1000f).ToString("0", CultureInfo.InvariantCulture) + " mm, triangles " + tris0 +
                            " (levels 0 and 1, all passes), fights " + fights + " in " + sorted.Count + " pairs (" + alike +
                            " more overlaps draw the same either way: not seen), " + watch.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s");
            foreach (var p in passes) text.AppendLine("  " + p);
            if (bake) text.AppendLine("pushes " + pushes.Count + " triangles (" + settled + " pushed on after a look where the pushes put them); cannot push " + stuck + " (grey boxes / runtime meshes, or faces an earlier level or clock time placed - the check as drawn tells whether a fight is left)");
            foreach (var s in stuckAt.Distinct().Take(80)) text.AppendLine("  cannot: " + s);
            text.AppendLine("area m² | faces | gap mm | middle (kitchen x y z) | normal | A | B | clock | one of them");
            foreach (var p in sorted)
            {
                var mid = section.InverseTransformPoint(p.sum / Mathf.Max(p.area, 1e-6f));
                var n = section.InverseTransformDirection(p.normal);
                string A = Name(p.a, section), B = Name(p.b, section);
                text.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0,8:0.000} | {1,5} | {2,4:0.0} | ({3:0.00} {4:0.00} {5:0.00}) | ({6:0.0} {7:0.0} {8:0.0}) | {9} | {10} | {11} | {12}",
                    p.area, p.count, p.gap * 1000f, mid.x, mid.y, mid.z, n.x, n.y, n.z, A, p.a == p.b ? "(itself)" : B, p.times.Trim(), p.sample));
                csv.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0:0.0000},{1},{2:0.0},{3:0.00},{4:0.00},{5:0.00},{6:0.00},{7:0.00},{8:0.00},\"{9}\",\"{10}\",\"{11}\"",
                    p.area, p.count, p.gap * 1000f, mid.x, mid.y, mid.z, n.x, n.y, n.z, A, B, p.times.Trim()));
            }
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "zfight.txt"), text.ToString());
            File.WriteAllText(Path.Combine(folder, "zfight.csv"), csv.ToString());
            string result = "z-fighting: " + sorted.Count + " pairs, " + sorted.Sum(p => p.area).ToString("0.0", CultureInfo.InvariantCulture) + " m² (zfight.txt)";
            if (bake) result += "; " + WriteFix(Path.Combine(folder, "zfix.txt"));
            return result;
        }

        // the renderer's path, and what it draws: [mesh asset or "runtime"], so a grey box (Unity's Cube...) shows as one
        static string Name(int r, Transform section)
        {
            var rend = renderers[r];
            if (rend == null) return "(gone)";
            var mf = rend.GetComponent<MeshFilter>();
            var mesh = mf != null ? mf.sharedMesh : null;
            string what = mesh == null ? "-" : Fixable(r) ? mesh.name : "runtime " + mesh.name;
            return PathOf(rend.transform, section) + " [" + what + "]";
        }

        static bool Skip(Renderer r)
        {
            // RoyalKitchenFx's overlays and the warning rims (see the top)
            if (r.name.StartsWith("RK fx ", StringComparison.Ordinal)) return true;
            if (r.name.EndsWith("(warning rim)", StringComparison.Ordinal)) return true;
            return false;
        }

        static List<Tri> Collect(Transform section, int level)
        {
            var inLod = new HashSet<Renderer>();
            var here = new HashSet<Renderer>();
            foreach (var g in section.GetComponentsInChildren<LODGroup>(false))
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
                if (Skip(r)) continue;
                if (inLod.Contains(r) && !here.Contains(r)) continue;
                if (!r.TryGetComponent<MeshFilter>(out var mf) || mf.sharedMesh == null) continue;
                var mesh = mf.sharedMesh;
                Vector3[] v;
                Vector2[] uv;
                try { v = mesh.vertices; uv = mesh.uv; } catch { continue; }
                if (v == null || v.Length == 0) continue;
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

        static void Fights(List<Tri> tris, List<(int, int)> edges, float residual = 0f)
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
                // R1097: the box test leaves the plane gap the pair may have, not 1 mm (two axis-aligned faces 1 - 7 mm
                // apart overlap no box and were never compared)
                float limit = residual > 0f ? residual : bake ? GapNear : Gap, slack = limit + .001f;
                for (int i = 0; i < list.Count; i++)
                {
                    var ti = tris[list[i]];
                    bool iHere = keyOf[list[i]] == kv.Key;
                    for (int j = i + 1; j < list.Count; j++)
                    {
                        var tj = tris[list[j]];
                        if (tj.min[axis] > ti.max[axis] + slack) break;
                        if (!iHere && keyOf[list[j]] != kv.Key) continue;
                        if (tj.min.x > ti.max.x + slack || tj.max.x < ti.min.x - slack || tj.min.y > ti.max.y + slack || tj.max.y < ti.min.y - slack ||
                            tj.min.z > ti.max.z + slack || tj.max.z < ti.min.z - slack) continue;
                        if (ti.r == tj.r && ti.sub == tj.sub && ti.index == tj.index) continue;
                        var ni = Normal(ti);
                        var nj = Normal(tj);
                        if (Vector3.Dot(ni, nj) < .9995f) continue;
                        float gap = Mathf.Max(Mathf.Abs(Vector3.Dot(ni, tj.a - ti.a)), Mathf.Abs(Vector3.Dot(ni, tj.b - ti.a)), Mathf.Abs(Vector3.Dot(ni, tj.c - ti.a)));
                        gap = Mathf.Max(gap, Mathf.Abs(Vector3.Dot(nj, ti.a - tj.a)), Mathf.Abs(Vector3.Dot(nj, ti.b - tj.a)), Mathf.Abs(Vector3.Dot(nj, ti.c - tj.a)));
                        if (gap > limit) continue;
                        float area = Overlap(ti, tj, u, vv, out var mid);
                        if (area < MinOverlap) continue;
                        if (Same(ti, tj, mid)) { if (residual <= 0f) alike++; continue; }
                        edges.Add((list[i], list[j]));
                        if (residual > 0f) continue;   // Settle's look at the pushed faces: nothing recorded
                        if (gap > Gap) continue;   // a neighbour only (GapNear), not a fight
                        fights++;
                        int ra = Mathf.Min(ti.r, tj.r), rb = Mathf.Max(ti.r, tj.r);
                        // pairs of renderers; a moving pair is found at another place at another time, so the plane is not in
                        // the key - this pass's are put with the others' at its end (Pass), the larger kept
                        long pk = (long)ra * 1000003L + rb;
                        if (!passPairs.TryGetValue(pk, out var p)) passPairs[pk] = p = new Pair { a = ra, b = rb, normal = ni };
                        if (p.sample == null)
                            p.sample = string.Format(CultureInfo.InvariantCulture, "tri {0}/{1} and {2}/{3}", ti.sub, ti.index, tj.sub, tj.index);
                        p.count++;
                        p.area += area;
                        p.sum += mid * area;
                        p.normal = ni;
                        p.gap = Mathf.Max(p.gap, gap);
                    }
                }
            }
        }

        static readonly Dictionary<int, bool> fixable = new Dictionary<int, bool>();
        // how far each triangle has been put forward (along its normal, metres), by mesh: a mesh several renderers draw is
        // pushed once (WriteFix), so its triangles are placed once
        static readonly Dictionary<(int mesh, int sub, int index), float> decided = new Dictionary<(int mesh, int sub, int index), float>();

        static (int, int, int) MeshKey(Tri t)
        {
            var mf = renderers[t.r] != null ? renderers[t.r].GetComponent<MeshFilter>() : null;
            int id = mf != null && mf.sharedMesh != null ? mf.sharedMesh.GetInstanceID() : -1 - t.r;
            return (id, t.sub, t.index);
        }

        static bool Fixable(int r)
        {
            var rend = renderers[r];
            var mf = rend != null ? rend.GetComponent<MeshFilter>() : null;
            var path = mf != null && mf.sharedMesh != null ? AssetDatabase.GetAssetPath(mf.sharedMesh) : "";
            return path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase);
        }

        // The layers (see the top): pushes, in each renderer's mesh's own frame, kept as the longest asked of a triangle.
        static void Layers(List<Tri> tris, List<(int, int)> edges, Transform section)
        {
            var near = new Dictionary<int, List<int>>();
            foreach (var (a, b) in edges)
            {
                if (!near.TryGetValue(a, out var la)) near[a] = la = new List<int>();
                if (!near.TryGetValue(b, out var lb)) near[b] = lb = new List<int>();
                la.Add(b);
                lb.Add(a);
            }
            fixable.Clear();
            bool Can(int r)
            {
                if (fixable.TryGetValue(r, out bool f)) return f;
                return fixable[r] = Fixable(r);
            }
            var seen = new HashSet<int>();
            foreach (var start in near.Keys)
            {
                if (!seen.Add(start)) continue;
                var group = new List<int> { start };
                for (int i = 0; i < group.Count; i++)
                    foreach (var x in near[group[i]])
                        if (seen.Add(x)) group.Add(x);
                // what cannot move first (grey boxes, runtime meshes, and triangles an earlier level or clock time already
                // placed), then the largest
                bool Free(int t) => Can(tris[t].r) && !decided.ContainsKey(MeshKey(tris[t]));
                group.Sort((p, q) =>
                {
                    int f = Free(p).CompareTo(Free(q));
                    return f != 0 ? f : tris[q].area.CompareTo(tris[p].area);
                });
                // where each one stands along the group's normal once placed (12-16: not "layer k = k x 3 mm over the group's first" as
                // the gallery's - a face already a few mm out then met a pushed one at the same height)
                var stands = new Dictionary<int, float>();
                var n = Normal(tris[group[0]]);
                float d0 = Vector3.Dot(n, Centre(tris[group[0]]));
                foreach (var t in group)
                {
                    var tri = tris[t];
                    var mk = MeshKey(tri);
                    // a triangle placed at an earlier level (a part with no far half is drawn at both) or clock time stands
                    // where it was put and does not move again (12-16: two levels each pushing it their own way, the larger
                    // kept, undid the other level's spacing)
                    bool placed = decided.TryGetValue(mk, out float was);
                    float now = Vector3.Dot(n, Centre(tri)) - d0 + (placed ? was : 0f), want = now;
                    foreach (var x in near[t]) if (stands.TryGetValue(x, out float sx)) want = Mathf.Max(want, sx + Layer);
                    stands[t] = want;
                    if (want - now < .0002f)
                    {
                        if (!placed) decided[mk] = 0f;   // placed where it is: it stays there at the next level too
                        continue;
                    }
                    if (!Can(tri.r) || placed)
                    {
                        stuck++;
                        stuckAt.Add(PathOf(renderers[tri.r].transform, section) + " at " + section.InverseTransformPoint(Centre(tri)).ToString("F2"));
                        stands[t] = now;
                        continue;
                    }
                    decided[mk] = want - now;
                    var world = Normal(tri) * (want - now);
                    var local = renderers[tri.r].transform.worldToLocalMatrix.MultiplyVector(world);
                    var key = (tri.r, tri.sub, tri.index);
                    if (!pushes.TryGetValue(key, out var had) || had.sqrMagnitude < local.sqrMagnitude) pushes[key] = local;
                }
            }
        }

        // After Layers: the faces looked at again where the pushes put them (12-16: two faces that drew the same - one
        // material, one texture point - were no fight and so not each other's neighbours; one of them pushed for another
        // came to rest on the other off its texture point, and they fought). What still fights within 2.5 mm is pushed on:
        // the one that can move (the smaller if both can) to 3 mm in front of the other. Up to three rounds.
        static int settled;

        static void Settle(List<Tri> tris, Transform section)
        {
            for (int round = 0; round < 3; round++)
            {
                var moved = new List<Tri>(tris.Count);
                foreach (var t in tris) moved.Add(Shifted(t));
                var left = new List<(int, int)>();
                Fights(moved, left, GapCheck + .0005f);
                if (left.Count == 0) return;
                foreach (var (a, b) in left)
                {
                    bool ca = CanMove(tris[a].r), cb = CanMove(tris[b].r);
                    if (!ca && !cb)
                    {
                        stuck++;
                        stuckAt.Add(PathOf(renderers[tris[a].r].transform, section) + " / " + PathOf(renderers[tris[b].r].transform, section) + " at " +
                                    section.InverseTransformPoint(Centre(moved[a])).ToString("F2") + " (after the pushes)");
                        continue;
                    }
                    int mover = ca && (!cb || tris[a].area <= tris[b].area) ? a : b, other = mover == a ? b : a;
                    var n = Normal(tris[mover]);
                    float need = Vector3.Dot(n, Centre(moved[other])) + Layer - Vector3.Dot(n, Centre(moved[mover]));
                    if (need <= .0002f) continue;
                    var mk = MeshKey(tris[mover]);
                    float total = (decided.TryGetValue(mk, out float w) ? w : 0f) + need;
                    decided[mk] = total;
                    var tri = tris[mover];
                    pushes[(tri.r, tri.sub, tri.index)] = renderers[tri.r].transform.worldToLocalMatrix.MultiplyVector(n * total);
                    moved[mover] = Shifted(tri);
                    settled++;
                }
            }
        }

        static Tri Shifted(Tri t)
        {
            if (!decided.TryGetValue(MeshKey(t), out float off) || off == 0f) return t;
            var d = Normal(t) * off;
            return Make(t.a + d, t.b + d, t.c + d, t.ua, t.ub, t.uc, t.r, t.mat, t.sub, t.index, t.area);
        }

        static bool CanMove(int r)
        {
            if (fixable.TryGetValue(r, out bool f)) return f;
            return fixable[r] = Fixable(r);
        }

        // zfix.txt: "M <mesh key>" then "T <submesh> <triangle> <x> <y> <z>" (the push in the mesh's frame); a mesh drawn by
        // several renderers is pushed once (the first renderer's pushes).
        static string WriteFix(string path)
        {
            var byMesh = new Dictionary<Mesh, Dictionary<(int sub, int index), Vector3>>();
            var owner = new Dictionary<Mesh, int>();
            foreach (var kv in pushes)
            {
                var mesh = renderers[kv.Key.r].GetComponent<MeshFilter>().sharedMesh;
                if (owner.TryGetValue(mesh, out int o) && o != kv.Key.r) continue;
                owner[mesh] = kv.Key.r;
                if (!byMesh.TryGetValue(mesh, out var list)) byMesh[mesh] = list = new Dictionary<(int, int), Vector3>();
                var k = (kv.Key.sub, kv.Key.index);
                if (!list.TryGetValue(k, out var had) || had.sqrMagnitude < kv.Value.sqrMagnitude) list[k] = kv.Value;
            }
            var text = new StringBuilder("# R1097 12-16 royal kitchen z-fighting pushes (RoyalKitchenZFight -rkZFix; read by RoyalKitchenDressing.ZFix)\n");
            int count = 0;
            foreach (var kv in byMesh.OrderBy(k => k.Key.name, StringComparer.Ordinal))
            {
                text.Append("M ").Append(RoyalKitchenDressing.ZFixKey(kv.Key)).Append('\n');
                foreach (var t in kv.Value.OrderBy(x => x.Key.sub).ThenBy(x => x.Key.index))
                {
                    text.Append(string.Format(CultureInfo.InvariantCulture, "T {0} {1} {2:G6} {3:G6} {4:G6}\n", t.Key.sub, t.Key.index, t.Value.x, t.Value.y, t.Value.z));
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

        static bool Same(Tri p, Tri q, Vector3 at)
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
