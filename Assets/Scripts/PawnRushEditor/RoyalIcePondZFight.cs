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
    // R1120 12-21 (production step 8, the user "확인 다음 단계"; no camera check, the user: "카메라 뚦림은 하지마"): the royal
    // ice pond's copy of the menagerie's scan (itself the clock tower's), called by RoyalIcePondPlayShots after its pictures in
    // the same Play batch (Tools/Run-RoyalIcePond.ps1 -Shots -ZFight / -ZFix; -ipZFight / -ipZFix). Its notes, as they were:
    // R1098 12-16 (the user: "왕의 시계탑 … z-fighting 있는 곳 많아서 없게 고쳐"): where two drawn faces lie in one plane,
    // facing the same way, over each other, and draw differently there (another material or another texture point) - the
    // depth test cannot tell them apart and they flicker as the camera moves. The portrait gallery's scan (PortraitGalleryZFight,
    // R1083 12-16) for the clock tower, in its own file so neither map's fixes touch the other's. Called by
    // RoyalClockTowerPlayShots after its pictures, in the same Play Mode batch on the project copy, so the dressing (models,
    // grey boxes still drawing, the far LOD halves, the small-part cull) is all there.
    //   -ctZFight: the scan, as the game draws it (with RoyalIcePondDressing.ZFix's pushes) - zfight.txt / .csv;
    //   -ctZFix:   the same without the pushes, and from it the pushes themselves - zfix.txt, copied by
    //              Tools/Run-RoyalClockTower.ps1 to Assets/Resources/RoyalClockTower/zfix.txt (RoyalIcePondDressing.ZFix
    //              reads it).
    // The scan:
    //   - every mesh renderer drawn at a level: enabled, not forced off, in its LOD group's level (0, then 1: the near
    //     parts and the far halves apart; a part with no level 1 - the one-level small-part cull - in both);
    //   - its triangles in the world, 20 cm² and up; a two-sided material's (Cull Off) both ways;
    //   - grouped by plane (the normal to about 1°, the offset in 4 mm steps, with the next step), swept along one axis;
    //     two truly in one plane (normals within 1.8°, every corner within 4 mm of the other's plane - 2 mm in the check
    //     as drawn, the pushes being 3 mm) that overlap by 5 cm² or more and draw differently there make a fight;
    //   - not PortraitGalleryWarnLook's warning rims (the same mesh again, put out along the normals by its shader).
    // Each pair is marked model / grey (a builder's piece still drawing), and the totals by kind head the list.
    // The pushes: the triangles that fight, in groups that touch, from the grey boxes and runtime meshes (which cannot
    // move) and then the largest down: each one the nearest place at or in front of where it is that stands 3 mm clear of
    // every one it fights already placed (the gallery measures layers from the group's first instead, which left faces
    // that start 1 to 4 mm apart within 2 mm again). A pushed triangle gets its own corners (its neighbours stay).
    // The moving parts (pendulum, drums, hammers, slats, hand) are scanned where the clock has them at the scan.
    public static class RoyalIcePondZFight
    {
        const float MinTri = .002f, MinOverlap = .0005f, Step = .004f, NormalCells = 60f, Layer = .003f;
        // two faces closer than this are one plane: 4 mm when finding what to push, 2 mm when checking what is drawn (the
        // pushes stand 3 mm apart)
        const float GapFind = .004f, GapCheck = .002f;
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
            // the pushes in the world, per triangle (renderer, submesh, index); written in each mesh's own frame at the end
            var pushes = new Dictionary<(int r, int sub, int index), Vector3>();
            int tris0 = 0, fights = 0, alike = 0, stuck = 0;
            var stuckAt = new List<string>();
            var levelZero = new HashSet<int>();
            for (int level = 0; level < 2; level++)
            {
                var raw = Collect(section, level, renderers, rIndex);
                tris0 += raw.Count;
                if (level == 0) foreach (var t in raw) levelZero.Add(t.r);
                // R1098: a part drawn at both levels (no far half - the small-part cull) keeps the place level 0 gave it
                // (pushed already), so level 1 only moves what fights it; else the larger of the two pushes would undo one
                var tris = bake ? Pushed(raw, pushes) : raw;
                var edges = new List<(int, int)>();
                Fights(tris, renderers, edges, pairs, ref alike);
                fights += edges.Count;
                if (!bake) continue;
                var before = level == 0 ? null : levelZero;
                Layers(tris, renderers, edges, pushes, before, ref stuck, stuckAt, section);
                // R1098: a push can bring a face onto one it was more than 4 mm from: look again where the pushes put
                // everything and move only what now fights (what stands clear already stays), a few rounds
                for (int round = 0; round < 4; round++)
                {
                    tris = Pushed(raw, pushes);
                    var again = new List<(int, int)>();
                    int unused = 0;
                    Fights(tris, renderers, again, new Dictionary<long, Pair>(), ref unused);
                    if (Layers(tris, renderers, again, pushes, before, ref stuck, stuckAt, section) == 0) break;
                }
            }

            var sorted = pairs.Values.OrderByDescending(p => p.area).ToList();
            var text = new StringBuilder();
            var csv = new StringBuilder("area_m2,count,gap_mm,x,y,z,nx,ny,nz,kind,a,b\n");
            text.AppendLine("R1120 royal ice pond z-fighting scan (" + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + ", " +
                            (bake ? "without the pushes (-ipZFix)" : "as drawn, with the pushes") + ")");
            text.AppendLine("renderers " + renderers.Count + ", one plane within " + (Gap * 1000f).ToString("0", CultureInfo.InvariantCulture) + " mm, triangles " + tris0 + " (levels 0 and 1), fights " + fights + " in " + sorted.Count +
                            " pairs (" + alike + " more overlaps draw the same either way: not seen), " +
                            watch.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s");
            foreach (var g in sorted.GroupBy(p => Kind(renderers, p)).OrderBy(g => g.Key, StringComparer.Ordinal))
                text.AppendLine("  " + g.Key + ": " + g.Count() + " pairs, " + g.Sum(p => p.area).ToString("0.00", CultureInfo.InvariantCulture) + " m²");
            if (bake) text.AppendLine("pushes " + pushes.Count + " triangles; cannot push " + stuck + " (grey boxes / runtime meshes over each other)");
            foreach (var s in stuckAt.Distinct().Take(60)) text.AppendLine("  cannot: " + s);
            text.AppendLine("area m² | faces | gap mm | middle (section x y z) | normal | kind | A | B");
            foreach (var p in sorted)
            {
                var mid = section.InverseTransformPoint(p.sum / Mathf.Max(p.area, 1e-6f));
                var n = section.InverseTransformDirection(p.normal);
                string A = PathOf(renderers[p.a].transform, section), B = PathOf(renderers[p.b].transform, section);
                string kind = Kind(renderers, p);
                text.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0,8:0.000} | {1,5} | {2,4:0.0} | ({3:0.00} {4:0.00} {5:0.00}) | ({6:0.0} {7:0.0} {8:0.0}) | {9} | {10} | {11}",
                    p.area, p.count, p.gap * 1000f, mid.x, mid.y, mid.z, n.x, n.y, n.z, kind, A, p.a == p.b ? "(itself)" : B));
                csv.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0:0.0000},{1},{2:0.0},{3:0.00},{4:0.00},{5:0.00},{6:0.00},{7:0.00},{8:0.00},{9},\"{10}\",\"{11}\"",
                    p.area, p.count, p.gap * 1000f, mid.x, mid.y, mid.z, n.x, n.y, n.z, kind, A, B));
            }
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "zfight.txt"), text.ToString());
            File.WriteAllText(Path.Combine(folder, "zfight.csv"), csv.ToString());
            string result = "z-fighting: " + sorted.Count + " pairs, " + sorted.Sum(p => p.area).ToString("0.00", CultureInfo.InvariantCulture) + " m² (zfight.txt)";
            if (bake) result += "; " + WriteFix(renderers, pushes, Path.Combine(folder, "zfix.txt"));
            return result;
        }

        // model-model, model-grey or grey-grey (a grey box is a builder's piece, not under a hung "<fbx> (model)")
        static string Kind(List<Renderer> renderers, Pair p)
        {
            bool a = InModel(renderers[p.a].transform), b = InModel(renderers[p.b].transform);
            return a && b ? "model-model" : a || b ? "model-grey" : "grey-grey";
        }

        static bool InModel(Transform t)
        {
            for (var x = t; x != null; x = x.parent)
                if (x.name.EndsWith(" (model)", StringComparison.Ordinal)) return true;
            return false;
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
                // R1120 12-21: the solved pond water (RoyalIcePondWater) - its shader lifts the sheet to the solved surface and
                // builds the particles' quads from a buffer: the meshes on the CPU are not what is drawn
                if (r.GetComponentInParent<RoyalIcePondWater>() != null) continue;
                if (inLod.Contains(r) && !here.Contains(r)) continue;
                if (!r.TryGetComponent<MeshFilter>(out var mf) || mf.sharedMesh == null) continue;
                var mesh = mf.sharedMesh;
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

        static void Fights(List<Tri> tris, List<Renderer> renderers, List<(int, int)> edges, Dictionary<long, Pair> pairs, ref int alike)
        {
            float slack = Gap + .001f;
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
                        // R1098 12-16: the boxes compared with the plane test's own slack (Gap) and 1 mm more: with 1 mm alone,
                        // two faces square to an axis 1 to 4 mm apart were never compared (the flag drill yard's session found it)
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

        // The layers (see the top): pushes in the world, added to what level 0 gave a part drawn at both levels.
        static int Layers(List<Tri> tris, List<Renderer> renderers, List<(int, int)> edges, Dictionary<(int, int, int), Vector3> pushes,
                           HashSet<int> placedBefore, ref int stuck, List<string> stuckAt, Transform section)
        {
            var near = new Dictionary<int, List<int>>();
            foreach (var (a, b) in edges)
            {
                if (!near.TryGetValue(a, out var la)) near[a] = la = new List<int>();
                if (!near.TryGetValue(b, out var lb)) near[b] = lb = new List<int>();
                la.Add(b);
                lb.Add(a);
            }
            int movedAll = 0;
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
                // what cannot move first, then (level 1) what level 0 placed already, then the largest
                group.Sort((p, q) =>
                {
                    int f = Fixable(tris[p].r).CompareTo(Fixable(tris[q].r));
                    if (f != 0) return f;
                    if (placedBefore != null)
                    {
                        int g = placedBefore.Contains(tris[q].r).CompareTo(placedBefore.Contains(tris[p].r));
                        if (g != 0) return g;
                    }
                    return tris[q].area.CompareTo(tris[p].area);
                });
                // Where each one ends up along the group's normal (R1098: from where it really is, not from the group's first:
                // faces that start 1 to 4 mm apart would otherwise land within 2 mm of each other again). Each in turn takes
                // the nearest place at or in front of where it is that stands a layer (3 mm) clear of every one it fights
                // that is already placed; only forward, never back.
                var at = new Dictionary<int, float>();
                var move = new Dictionary<int, Vector3>();
                var n = Normal(tris[group[0]]);
                foreach (var t in group)
                {
                    var tri = tris[t];
                    float now = Vector3.Dot(n, Centre(tri)), place = now;
                    var placed = new List<float>();
                    foreach (var x in near[t]) if (at.TryGetValue(x, out float px)) placed.Add(px);
                    placed.Sort();
                    for (bool moved = true; moved;)
                    {
                        moved = false;
                        foreach (var px in placed)
                            if (Mathf.Abs(place - px) < Layer - .0001f)
                            {
                                place = px + Layer;
                                moved = true;
                            }
                    }
                    at[t] = place;
                    if (place - now < .0002f) continue;
                    if (!Fixable(tri.r))
                    {
                        stuck++;
                        stuckAt.Add(PathOf(renderers[tri.r].transform, section) + " at " + section.InverseTransformPoint(Centre(tri)).ToString("F2"));
                        at[t] = now;
                        continue;
                    }
                    move[t] = Normal(tri) * (place - now);
                }
                // Then by the corners, as the check measures (R1098): a long face a hair off the others' plane can stand
                // 3 mm clear at its middle and within 2 mm at an end. Every pair that fights is measured again where the
                // pushes put it, and the one in front (or the one that can move) goes on until they are a layer apart.
                var pairsHere = new List<(int, int)>();
                foreach (var t in group) foreach (var x in near[t]) if (t < x) pairsHere.Add((t, x));
                for (int round = 0; round < 6; round++)
                {
                    bool changed = false;
                    foreach (var (p, q) in pairsHere)
                    {
                        Tri tp = Moved(tris[p], Get(move, p)), tq = Moved(tris[q], Get(move, q));
                        bool pFront = Vector3.Dot(n, Centre(tp)) >= Vector3.Dot(n, Centre(tq));
                        int front = pFront ? p : q, back = pFront ? q : p;
                        float gap = Clear(pFront ? tp : tq, pFront ? tq : tp);
                        if (gap >= Layer - .0002f) continue;
                        float need = Layer - gap;
                        if (Fixable(tris[front].r)) move[front] = Get(move, front) + Normal(tris[front]) * need;
                        else if (Fixable(tris[back].r)) move[back] = Get(move, back) - Normal(tris[back]) * need;
                        else continue;
                        changed = true;
                    }
                    if (!changed) break;
                }
                foreach (var kv in move)
                {
                    if (kv.Value.sqrMagnitude > 1e-8f) movedAll++;
                    var key = (tris[kv.Key].r, tris[kv.Key].sub, tris[kv.Key].index);
                    pushes[key] = Get(pushes, key) + kv.Value;
                }
            }
            return movedAll;
        }

        static List<Tri> Pushed(List<Tri> raw, Dictionary<(int r, int sub, int index), Vector3> pushes)
        {
            var list = new List<Tri>(raw.Count);
            foreach (var t in raw) list.Add(pushes.TryGetValue((t.r, t.sub, t.index), out var p) ? Moved(t, p) : t);
            return list;
        }

        static Vector3 Get<T>(Dictionary<T, Vector3> d, T k) => d.TryGetValue(k, out var v) ? v : Vector3.zero;

        static Tri Moved(Tri t, Vector3 by)
        {
            if (by == Vector3.zero) return t;
            t.a += by; t.b += by; t.c += by; t.min += by; t.max += by;
            return t;
        }

        // How far `front` stands clear of `back` at its nearest corner: each one's corners measured from the other's plane,
        // along that plane's normal (front's up from back's plane, back's down from front's); below 0 they cross. The
        // check's measure (the farthest corner, either way) is at least this.
        static float Clear(Tri front, Tri back)
        {
            Vector3 nf = Normal(front), nb = Normal(back);
            float s = Mathf.Min(Vector3.Dot(nb, front.a - back.a), Mathf.Min(Vector3.Dot(nb, front.b - back.a), Vector3.Dot(nb, front.c - back.a)));
            return Mathf.Min(s, Mathf.Min(Vector3.Dot(nf, front.a - back.a), Mathf.Min(Vector3.Dot(nf, front.a - back.b), Vector3.Dot(nf, front.a - back.c))));
        }

        // zfix.txt: "M <mesh key>" then "T <submesh> <triangle> <x> <y> <z>" (the push in the mesh's frame); a mesh drawn by
        // several renderers is pushed once (the first renderer's pushes).
        static string WriteFix(List<Renderer> renderers, Dictionary<(int r, int sub, int index), Vector3> pushes, string path)
        {
            var byMesh = new Dictionary<Mesh, List<((int r, int sub, int index) key, Vector3 v)>>();
            var owner = new Dictionary<Mesh, int>();
            foreach (var kv in pushes)
            {
                var mesh = renderers[kv.Key.r].GetComponent<MeshFilter>().sharedMesh;
                if (owner.TryGetValue(mesh, out int o) && o != kv.Key.r) continue;
                owner[mesh] = kv.Key.r;
                if (!byMesh.TryGetValue(mesh, out var list)) byMesh[mesh] = list = new List<((int, int, int), Vector3)>();
                list.Add((kv.Key, renderers[kv.Key.r].transform.worldToLocalMatrix.MultiplyVector(kv.Value)));
            }
            var text = new StringBuilder("# R1120 12-21 royal ice pond z-fighting pushes (RoyalIcePondZFight -ipZFix; read by RoyalIcePondDressing.ZFix)\n");
            int count = 0;
            foreach (var kv in byMesh.OrderBy(k => k.Key.name, StringComparer.Ordinal))
            {
                text.Append("M ").Append(RoyalIcePondDressing.ZFixKey(kv.Key)).Append('\n');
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
