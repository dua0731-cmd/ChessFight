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
    // R1080 12-16 (the user: "깃발 연무뜰 … z-fighting 있는 곳 많아서 없게 고쳐"): where two drawn faces lie in one plane,
    // facing the same way, over each other, and draw differently there (another material, another texture point, another
    // flat colour) - the depth test cannot tell them apart and they flicker as the camera moves. The portrait gallery's scan
    // (PortraitGalleryZFight, R1083) made for this map: called by FlagDrillYardPlayShots after its pictures, in the same Play
    // Mode batch on the project copy, so the dressing (the models, the grey boxes still drawing, the stone walls, the flag
    // cloth) is all there as the game draws it.
    //   -fdyZFight: the scan, as the game draws it (with FlagDrillYardDressing.ZFix's pushes) - zfight.txt / .csv;
    //   -fdyZFix:   the same without the pushes, and from it the pushes themselves - zfix.txt, copied by
    //               Tools/Run-FlagDrillYard.ps1 to Assets/Resources/FlagDrillYard/zfix.txt (FlagDrillYardDressing.ZFix reads it).
    // The scan:
    //   - every mesh renderer drawn: enabled, not forced off, in its LOD group's level (the drill yard's LOD groups are on
    //     the rigged people only, which are skinned and left out - they move; a level 1 pass runs only if a mesh renderer
    //     has one);
    //   - its triangles in the world, 20 cm² and up; a two-sided material's (Cull Off) both ways;
    //   - grouped by plane (the normal to about 1°, the offset in 4 mm steps, with the next step), swept along one axis,
    //     the two triangles' boxes compared as far apart as the faces may stand (the gallery's 1 mm missed two walls 3 mm
    //     apart: a wall's box is flat along its normal);
    //     two truly in one plane (normals within 1.8°, every corner within 4 mm of the other's plane - 2 mm in the check
    //     as drawn, the pushes being 3 mm) that overlap by 5 cm² or more and draw differently there make a fight;
    //   - two faces of one world-tiled material (ChessFight/WorldTiled: the stone walls FlagDrillYardDressing.Walls lays on
    //     the grey boxes, its texture taken from the world position, not the mesh's UV) draw the same: not a fight.
    //   - a face turned down on the yard's ground (y 0 or lower) is left out: no camera looks at it from under the ground.
    // The pushes (Layers): a model's triangle is one push for every copy of its mesh, so the places are worked out per
    // mesh triangle; the runtime meshes first (they cannot move: the flag cloth), then the grey boxes (pushed in a copy of
    // that box's own mesh, its collider untouched), then the models, each the largest first; each takes the nearest place
    // in front (0, 3, 6 mm ...) a layer clear of every face it fights or lies within 9 mm of. A copy of a model that fights
    // another copy of the same mesh on the same face, or that is scaled so the shared push would put it a different
    // distance out (the gallery's half-deep bays), is "split": drawn from a mesh of its own, pushed alone ("R" lines). A
    // pushed triangle gets its own corners (its neighbours stay). Then the faces are looked at again where the pushes put
    // them, as the check does (2 mm): what a shared push brings onto another face joins the layers (up to 4 rounds).
    public static class FlagDrillYardZFight
    {
        const float MinTri = .002f, MinOverlap = .0005f, Step = .004f, NormalCells = 60f, Layer = .003f;
        const float GapFind = .004f, GapCheck = .002f;
        static float Gap = GapFind;
        // finding the pushes, faces up to 9 mm apart are kept as neighbours to stand clear of (not counted as fights): a
        // face pushed 3 mm must not come to lie on one that was 5 mm in front of it
        const float GapNear = .009f;
        static float Near;

        struct Tri
        {
            public Vector3 a, b, c, min, max;
            public Vector2 ua, ub, uc;
            public int r, mat, sub, index;
            public bool back;   // the back of a two-sided triangle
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
            Near = bake ? GapNear : 0f;
            textured.Clear();
            under = 0;
            Split.Clear();
            Places.Clear();
            var renderers = new List<Renderer>();
            var rIndex = new Dictionary<Renderer, int>();
            var pairs = new Dictionary<long, Pair>();
            var pushes = new Dictionary<(int r, int sub, int index), Vector3>();
            int tris0 = 0, fights = 0, alike = 0, stuck = 0;
            var stuckAt = new List<string>();
            int levels = HasLevelOne(section) ? 2 : 1;
            for (int level = 0; level < levels; level++)
            {
                var tris = Collect(section, level, renderers, rIndex);
                tris0 += tris.Count;
                var edges = new List<(int, int)>();
                var nearEdges = new List<(int, int)>();
                Fights(tris, renderers, edges, nearEdges, pairs, ref alike);
                fights += edges.Count;
                if (!bake) continue;
                // a push is kept in the mesh's own frame: a copy scaled so that it would stand a different distance out than
                // it asked for (more than 0.6 mm off) is split - drawn from a mesh of its own - and the layers worked out again
                var levelPushes = new Dictionary<(int r, int sub, int index), Vector3>();
                int levelStuck = 0;
                var levelStuckAt = new List<string>();
                // then (as the clock tower's R1098 pass) look again where the pushes put everything, as the check does
                // (within 2 mm): a face a shared push brings onto one it stood clear of elsewhere - a corner pier's back,
                // pushed off a full bay's at one end, onto a half-deep bay's at the other - joins the layers, a few rounds
                var known = new HashSet<(int, int)>(edges);
                for (int again = 0; again < 4; again++)
                {
                    for (int round = 0; round < 4; round++)
                    {
                        levelPushes.Clear();
                        levelStuck = 0;
                        levelStuckAt.Clear();
                        Layers(tris, renderers, edges, nearEdges, levelPushes, ref levelStuck, levelStuckAt, section);
                        if (ScaleSplits(renderers, levelPushes) == 0) break;
                    }
                    var found = new List<(int, int)>();
                    int unused = 0;
                    Gap = GapCheck;
                    Near = 0f;
                    Fights(Pushed(tris, levelPushes), renderers, found, new List<(int, int)>(), new Dictionary<long, Pair>(), ref unused);
                    Gap = GapFind;
                    Near = GapNear;
                    int added = 0;
                    foreach (var e in found)
                        if (!known.Contains(e) && !known.Contains((e.Item2, e.Item1)) && known.Add(e)) { edges.Add(e); added++; }
                    if (added == 0) break;
                }
                stuck += levelStuck;
                stuckAt.AddRange(levelStuckAt);
                foreach (var kv in levelPushes)
                    if (!pushes.TryGetValue(kv.Key, out var had) || had.sqrMagnitude < kv.Value.sqrMagnitude) pushes[kv.Key] = kv.Value;
            }

            var sorted = pairs.Values.OrderByDescending(p => p.area).ToList();
            var text = new StringBuilder();
            var csv = new StringBuilder("area_m2,count,gap_mm,x,y,z,nx,ny,nz,a,b\n");
            text.AppendLine("R1080 flag drill yard z-fighting scan (" + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + ", " +
                            (bake ? "without the pushes (-fdyZFix)" : "as drawn, with the pushes") + ")");
            text.AppendLine("renderers " + renderers.Count + ", one plane within " + (Gap * 1000f).ToString("0", CultureInfo.InvariantCulture) + " mm, triangles " + tris0 +
                            " (levels " + (levels == 2 ? "0 and 1" : "0") + "), fights " + fights + " in " + sorted.Count +
                            " pairs (" + alike + " more overlaps draw the same either way: not seen; " + under +
                            " triangles turned down on the ground left out), " +
                            watch.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s");
            if (bake) text.AppendLine("pushes " + pushes.Count + " triangles; cannot push " + stuck + " (runtime meshes: the flag cloth)");
            foreach (var s in stuckAt.Distinct().Take(60)) text.AppendLine("  cannot: " + s);
            text.AppendLine("area m² | faces | gap mm | middle (section x y z) | normal | A [material] | B [material]");
            foreach (var p in sorted)
            {
                var mid = section.InverseTransformPoint(p.sum / Mathf.Max(p.area, 1e-6f));
                var n = section.InverseTransformDirection(p.normal);
                string A = Describe(renderers[p.a], section), B = Describe(renderers[p.b], section);
                text.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0,8:0.000} | {1,5} | {2,4:0.0} | ({3:0.00} {4:0.00} {5:0.00}) | ({6:0.0} {7:0.0} {8:0.0}) | {9} | {10}",
                    p.area, p.count, p.gap * 1000f, mid.x, mid.y, mid.z, n.x, n.y, n.z, A, p.a == p.b ? "(itself)" : B));
                csv.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0:0.0000},{1},{2:0.0},{3:0.00},{4:0.00},{5:0.00},{6:0.00},{7:0.00},{8:0.00},\"{9}\",\"{10}\"",
                    p.area, p.count, p.gap * 1000f, mid.x, mid.y, mid.z, n.x, n.y, n.z, A, B));
            }
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "zfight.txt"), text.ToString());
            File.WriteAllText(Path.Combine(folder, "zfight.csv"), csv.ToString());
            string result = "z-fighting: " + sorted.Count + " pairs, " + sorted.Sum(p => p.area).ToString("0.00", CultureInfo.InvariantCulture) + " m² (zfight.txt)";
            if (bake) result += "; " + WriteFix(renderers, pushes, Path.Combine(folder, "zfix.txt"));
            if (bake) File.WriteAllText(Path.Combine(folder, "zfix_places.csv"), "x,y,z,nx,ny,nz,push_mm,tier,copies,neighbours,renderer\n" + Places);
            return result;
        }

        static bool HasLevelOne(Transform section)
        {
            foreach (var g in section.GetComponentsInChildren<LODGroup>(true))
            {
                if (!g.enabled) continue;
                var lods = g.GetLODs();
                if (lods.Length < 2) continue;
                foreach (var l in lods)
                    foreach (var r in l.renderers)
                        if (r is MeshRenderer) return true;
            }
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
                        if (UnderGround(a, b, c, section)) { under++; continue; }
                        tris.Add(Make(a, b, c, uv[t[i]], uv[t[i + 1]], uv[t[i + 2]], index, id, s, i / 3, area));
                        if (both) tris.Add(Make(a, c, b, uv[t[i]], uv[t[i + 2]], uv[t[i + 1]], index, id, s, i / 3, area, true));
                    }
                }
            }
            return tris;
        }

        // The copies of a model whose triangles would stand out a different distance than asked once their mesh takes the
        // longest push any copy asks (a balustrade stretched along its length is pushed up as far as any other: kept;
        // the gallery's half-deep bays pushed out of their face are not): split. Returns how many were split now.
        static int ScaleSplits(List<Renderer> renderers, Dictionary<(int r, int sub, int index), Vector3> pushes)
        {
            var longest = new Dictionary<(Mesh, int, int), Vector3>();
            foreach (var kv in pushes)
            {
                if (Split.Contains(kv.Key.r) || Tier(renderers[kv.Key.r]) != 2) continue;
                var k = (renderers[kv.Key.r].GetComponent<MeshFilter>().sharedMesh, kv.Key.sub, kv.Key.index);
                if (!longest.TryGetValue(k, out var had) || had.sqrMagnitude < kv.Value.sqrMagnitude) longest[k] = kv.Value;
            }
            int n = 0;
            foreach (var kv in pushes)
            {
                if (Split.Contains(kv.Key.r) || Tier(renderers[kv.Key.r]) != 2) continue;
                var m = renderers[kv.Key.r].transform.localToWorldMatrix;
                var v = longest[(renderers[kv.Key.r].GetComponent<MeshFilter>().sharedMesh, kv.Key.sub, kv.Key.index)];
                if (Mathf.Abs(m.MultiplyVector(v).magnitude - m.MultiplyVector(kv.Value).magnitude) > .0006f && Split.Add(kv.Key.r)) n++;
            }
            return n;
        }

        // A face turned down on the yard's ground (section y 0 or lower): the underside of a slab or a model's foot, seen
        // only from under the ground, where no camera goes - its overlaps are not counted.
        static int under;

        // model copies drawn from a mesh of their own (see Layers): renderer indices of this scan
        static readonly HashSet<int> Split = new HashSet<int>();

        // every node that took a place in the last round, for zfix_places.csv (to see why a fight stays)
        static readonly StringBuilder Places = new StringBuilder();

        static bool UnderGround(Vector3 a, Vector3 b, Vector3 c, Transform section)
        {
            var n = section.InverseTransformDirection(Vector3.Cross(b - a, c - a).normalized);
            if (n.y > -.7f) return false;
            return section.InverseTransformPoint(a).y < .01f && section.InverseTransformPoint(b).y < .01f && section.InverseTransformPoint(c).y < .01f;
        }

        // What can stand forward: 2 a model's FBX mesh (pushed in the mesh, every copy of it); 1 a grey box drawn with one
        // of Unity's own meshes (the builder's cubes: pushed in a copy of that renderer's mesh only, found again by its
        // place under Content - the box's collider keeps its own size); 0 nothing (runtime meshes: the flag cloth).
        static int Tier(Renderer r)
        {
            var mf = r.GetComponent<MeshFilter>();
            var path = mf != null && mf.sharedMesh != null ? AssetDatabase.GetAssetPath(mf.sharedMesh) : "";
            if (path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) return 2;
            if (path.StartsWith("Library/unity default resources", StringComparison.OrdinalIgnoreCase) && ContentPath(r.transform) != null) return 1;
            return 0;
        }

        // "i/j/k" sibling indices from Content down to the renderer (null when it is not under Content).
        public static string ContentPath(Transform t)
        {
            var idx = new List<int>();
            for (var x = t; x != null; x = x.parent)
            {
                if (x.name == FlagDrillYardSection.ContentName && x.GetComponent<FlagDrillYardDressing>() != null)
                {
                    idx.Reverse();
                    return string.Join("/", idx);
                }
                idx.Add(x.GetSiblingIndex());
            }
            return null;
        }

        static List<Tri> Pushed(List<Tri> raw, Dictionary<(int r, int sub, int index), Vector3> pushes)
        {
            var list = new List<Tri>(raw.Count);
            foreach (var t in raw)
            {
                var m = t;
                if (pushes.TryGetValue((t.r, t.sub, t.index), out var by) && by != Vector3.zero)
                {
                    m.a += by; m.b += by; m.c += by; m.min += by; m.max += by;
                }
                list.Add(m);
            }
            return list;
        }

        static void Fights(List<Tri> tris, List<Renderer> renderers, List<(int, int)> edges, List<(int, int)> nearEdges, Dictionary<long, Pair> pairs, ref int alike)
        {
            float slack = Mathf.Max(Gap, Near) + .001f;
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
                if (Near > 0f && groups.TryGetValue(kv.Key + 2, out var far)) list.AddRange(far);
                if (Near > 0f && groups.TryGetValue(kv.Key + 3, out var farther)) list.AddRange(farther);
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
                        if (tj.min[axis] > ti.max[axis] + slack) break;
                        if (!iHere && keyOf[list[j]] != kv.Key) continue;
                        // boxes as far apart as the faces may stand (two walls 3 mm apart are 3 mm apart in x too)
                        if (tj.min.x > ti.max.x + slack || tj.max.x < ti.min.x - slack || tj.min.y > ti.max.y + slack || tj.max.y < ti.min.y - slack ||
                            tj.min.z > ti.max.z + slack || tj.max.z < ti.min.z - slack) continue;
                        if (ti.r == tj.r && ti.sub == tj.sub && ti.index == tj.index) continue;
                        var ni = Normal(ti);
                        var nj = Normal(tj);
                        if (Vector3.Dot(ni, nj) < .9995f) continue;
                        float gap = Mathf.Max(Mathf.Abs(Vector3.Dot(ni, tj.a - ti.a)), Mathf.Abs(Vector3.Dot(ni, tj.b - ti.a)), Mathf.Abs(Vector3.Dot(ni, tj.c - ti.a)));
                        gap = Mathf.Max(gap, Mathf.Abs(Vector3.Dot(nj, ti.a - tj.a)), Mathf.Abs(Vector3.Dot(nj, ti.b - tj.a)), Mathf.Abs(Vector3.Dot(nj, ti.c - tj.a)));
                        if (gap > Mathf.Max(Gap, Near)) continue;
                        float area = Overlap(ti, tj, u, vv, out var mid);
                        if (area < MinOverlap) continue;
                        if (Same(ti, tj, mid, renderers)) { if (gap <= Gap) alike++; continue; }
                        if (gap > Gap) { nearEdges.Add((list[i], list[j])); continue; }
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

        // The layers (see the top). A model's triangle is one push for every copy of its mesh, so the layers are worked out
        // on the mesh's triangles (one node for a triangle of a mesh, whichever copy of it fights) rather than on each
        // copy's: a pier's face that must stand in front of one bay and a bay's face that must stand in front of another
        // pier are both seen before either is pushed. Nodes in groups that touch, what cannot move first, then the grey
        // boxes, then the models, each the largest first; each node takes the nearest place in front of where it is (0, 3,
        // 6 mm ...) that stands a layer apart from every node it fights that already has its place (counting how far apart
        // the two are now). A node that fights another copy of itself in the same plane cannot be helped by a push of its
        // mesh: listed as "cannot" (it needs the model fixed, or one copy of its own).
        static void Layers(List<Tri> tris, List<Renderer> renderers, List<(int, int)> edges, List<(int, int)> nearEdges, Dictionary<(int, int, int), Vector3> pushes,
                           ref int stuck, List<string> stuckAt, Transform section)
        {
            Places.Clear();
            var tier = new Dictionary<int, int>();
            int TierOf(int r)
            {
                if (tier.TryGetValue(r, out int f)) return f;
                return tier[r] = Tier(renderers[r]);
            }
            // a triangle's node: its mesh's triangle for a model, its renderer's for anything else - and for a model copy
            // that fights another copy of the same mesh on the same face (rails laid end over end): that copy is "split",
            // drawn from a copy of its own mesh (written like a grey box, "R"), so its triangles are nodes of their own
            var nodeOf = new Dictionary<(int, int, int, int, bool), int>();
            var nodeTris = new List<List<int>>();
            (int, int, int, int, bool) KeyOf(int t)
            {
                var tri = tris[t];
                bool shared = TierOf(tri.r) == 2 && !Split.Contains(tri.r);
                int owner = shared ? renderers[tri.r].GetComponent<MeshFilter>().sharedMesh.GetInstanceID() : tri.r;
                return (shared ? 1 : 0, owner, tri.sub, tri.index, tri.back);
            }
            foreach (var (a, b) in edges)
                if (KeyOf(a).Equals(KeyOf(b)) && !Split.Contains(tris[a].r)) Split.Add(tris[b].r);
            int Node(int t)
            {
                var key = KeyOf(t);
                if (!nodeOf.TryGetValue(key, out int n))
                {
                    n = nodeTris.Count;
                    nodeOf[key] = n;
                    nodeTris.Add(new List<int>());
                }
                if (!nodeTris[n].Contains(t)) nodeTris[n].Add(t);
                return n;
            }
            // a node's fights: (other node, this triangle, that triangle)
            var near = new Dictionary<int, List<(int other, int me, int them)>>();
            foreach (var (a, b) in edges)
            {
                int na = Node(a), nb = Node(b);
                if (na == nb)
                {
                    stuck++;
                    stuckAt.Add("one face twice in one renderer: " + PathOf(renderers[tris[a].r].transform, section) + " at " + section.InverseTransformPoint(Centre(tris[a])).ToString("F2"));
                    continue;
                }
                if (!near.TryGetValue(na, out var la)) near[na] = la = new List<(int, int, int)>();
                if (!near.TryGetValue(nb, out var lb)) near[nb] = lb = new List<(int, int, int)>();
                la.Add((nb, a, b));
                lb.Add((na, b, a));
            }
            // the faces a few mm off: only to stand clear of
            foreach (var (a, b) in nearEdges)
            {
                int na = Node(a), nb = Node(b);
                if (na == nb) continue;
                if (!near.TryGetValue(na, out var la)) near[na] = la = new List<(int, int, int)>();
                if (!near.TryGetValue(nb, out var lb)) near[nb] = lb = new List<(int, int, int)>();
                la.Add((nb, a, b));
                lb.Add((na, b, a));
            }
            int NodeTier(int n) => TierOf(tris[nodeTris[n][0]].r);
            float NodeArea(int n) => tris[nodeTris[n][0]].area;
            var place = new Dictionary<int, float>();
            var seen = new HashSet<int>();
            foreach (var start in near.Keys)
            {
                if (!seen.Add(start)) continue;
                var group = new List<int> { start };
                for (int i = 0; i < group.Count; i++)
                    foreach (var x in near[group[i]])
                        if (seen.Add(x.other)) group.Add(x.other);
                group.Sort((p, q) =>
                {
                    int f = NodeTier(p).CompareTo(NodeTier(q));
                    return f != 0 ? f : NodeArea(q).CompareTo(NodeArea(p));
                });
                foreach (var v in group)
                {
                    // where each placed neighbour stands, measured from this node's own plane now (along its normal)
                    var others = new List<float>();
                    foreach (var (other, me, them) in near[v])
                        if (place.TryGetValue(other, out float po))
                        {
                            var n = Normal(tris[me]);
                            others.Add(po + Vector3.Dot(n, Centre(tris[them]) - Centre(tris[me])));
                        }
                    float p = 0f;
                    if (NodeTier(v) > 0)
                        for (int k = 0; k < 40; k++)
                        {
                            p = k * Layer;
                            bool clear = true;
                            foreach (var o in others) if (Mathf.Abs(p - o) < Layer - .0004f) { clear = false; break; }
                            if (clear) break;
                        }
                    else
                        foreach (var o in others)
                            if (Mathf.Abs(o) < Layer - .0004f)
                            {
                                stuck++;
                                stuckAt.Add(PathOf(renderers[tris[nodeTris[v][0]].r].transform, section) + " at " + section.InverseTransformPoint(Centre(tris[nodeTris[v][0]])).ToString("F2"));
                                break;
                            }
                    place[v] = p;
                    {
                        var t0 = tris[nodeTris[v][0]];
                        var c0 = section.InverseTransformPoint(Centre(t0));
                        var n0 = section.InverseTransformDirection(Normal(t0));
                        Places.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0:0.000},{1:0.000},{2:0.000},{3:0.00},{4:0.00},{5:0.00},{6:0.0},{7},{8},{9},\"{10}\"",
                            c0.x, c0.y, c0.z, n0.x, n0.y, n0.z, p * 1000f, NodeTier(v), nodeTris[v].Count, near[v].Count, PathOf(renderers[t0.r].transform, section) + (Split.Contains(t0.r) ? " (split)" : "")));
                    }
                    if (p <= 0f) continue;
                    foreach (var t in nodeTris[v])
                    {
                        var tri = tris[t];
                        var local = renderers[tri.r].transform.worldToLocalMatrix.MultiplyVector(Normal(tri) * p);
                        var key = (tri.r, tri.sub, tri.index);
                        if (!pushes.TryGetValue(key, out var had) || had.sqrMagnitude < local.sqrMagnitude) pushes[key] = local;
                    }
                }
            }
        }

        // zfix.txt: "M <mesh key>" then "T <submesh> <triangle> <x> <y> <z>" (the push in the mesh's frame). A mesh drawn by
        // several renderers gets each triangle's longest push of all of them (the same triangle's push always lies along
        // its own normal in the mesh's frame, so the longest covers the shorter).
        // A grey box's pushes (or a split model copy's): "R <sibling path under Content>|<name>|<vertices>" then its "T" lines,
        // for that renderer alone (in a copy of its own mesh).
        static string WriteFix(List<Renderer> renderers, Dictionary<(int r, int sub, int index), Vector3> pushes, string path)
        {
            var byMesh = new Dictionary<Mesh, Dictionary<(int sub, int index), Vector3>>();
            var byBox = new Dictionary<int, Dictionary<(int sub, int index), Vector3>>();
            foreach (var kv in pushes)
            {
                var mesh = renderers[kv.Key.r].GetComponent<MeshFilter>().sharedMesh;
                if (Tier(renderers[kv.Key.r]) == 1 || Split.Contains(kv.Key.r))
                {
                    if (!byBox.TryGetValue(kv.Key.r, out var own)) byBox[kv.Key.r] = own = new Dictionary<(int, int), Vector3>();
                    own[(kv.Key.sub, kv.Key.index)] = kv.Value;
                    continue;
                }
                if (!byMesh.TryGetValue(mesh, out var list)) byMesh[mesh] = list = new Dictionary<(int, int), Vector3>();
                var k = (kv.Key.sub, kv.Key.index);
                if (!list.TryGetValue(k, out var had) || had.sqrMagnitude < kv.Value.sqrMagnitude) list[k] = kv.Value;
            }
            // a split model copy gets its own block even with nothing to push (so the shared pushes leave it alone)
            foreach (var r in Split) if (!byBox.ContainsKey(r)) byBox[r] = new Dictionary<(int, int), Vector3>();
            var text = new StringBuilder("# R1080 12-16 flag drill yard z-fighting pushes (FlagDrillYardZFight -fdyZFix; read by FlagDrillYardDressing.ZFix)\n");
            int count = 0;
            foreach (var kv in byMesh.OrderBy(k => k.Key.name, StringComparer.Ordinal))
            {
                // the FBX it comes from (its Read/Write must be on, or the game cannot copy it: FlagDrillYardModelImport)
                text.Append("# ").Append(AssetDatabase.GetAssetPath(kv.Key)).Append('\n');
                text.Append("M ").Append(FlagDrillYardDressing.ZFixKey(kv.Key)).Append('\n');
                foreach (var t in kv.Value.OrderBy(x => x.Key.sub).ThenBy(x => x.Key.index))
                {
                    text.Append(string.Format(CultureInfo.InvariantCulture, "T {0} {1} {2:G6} {3:G6} {4:G6}\n", t.Key.sub, t.Key.index, t.Value.x, t.Value.y, t.Value.z));
                    count++;
                }
            }
            int boxTris = 0;
            foreach (var kv in byBox.OrderBy(k => FlagDrillYardDressing.ZFixBoxKey(renderers[k.Key].GetComponent<MeshFilter>(), ContentPath(renderers[k.Key].transform)), StringComparer.Ordinal))
            {
                if (Split.Contains(kv.Key)) text.Append("# ").Append(AssetDatabase.GetAssetPath(renderers[kv.Key].GetComponent<MeshFilter>().sharedMesh)).Append(" (one copy, its own mesh)\n");
                text.Append("R ").Append(FlagDrillYardDressing.ZFixBoxKey(renderers[kv.Key].GetComponent<MeshFilter>(), ContentPath(renderers[kv.Key].transform))).Append('\n');
                foreach (var t in kv.Value.OrderBy(x => x.Key.sub).ThenBy(x => x.Key.index))
                {
                    text.Append(string.Format(CultureInfo.InvariantCulture, "T {0} {1} {2:G6} {3:G6} {4:G6}\n", t.Key.sub, t.Key.index, t.Value.x, t.Value.y, t.Value.z));
                    boxTris++;
                }
            }
            File.WriteAllText(path, text.ToString());
            return "zfix.txt: " + byMesh.Count + " meshes, " + count + " triangles; " + byBox.Count + " grey boxes and model copies of their own, " + boxTris + " triangles";
        }

        static Tri Make(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc, int r, int mat, int sub, int index, float area, bool back = false) =>
            new Tri { a = a, b = b, c = c, ua = ua, ub = ub, uc = uc, r = r, mat = mat, sub = sub, index = index, area = area, back = back,
                      min = Vector3.Min(a, Vector3.Min(b, c)), max = Vector3.Max(a, Vector3.Max(b, c)) };

        static Vector3 Normal(Tri t) => Vector3.Cross(t.b - t.a, t.c - t.a).normalized;

        static Vector3 Centre(Tri t) => (t.a + t.b + t.c) / 3f;

        // Would the two draw the same there (same material, the same per-renderer colour, and the same texture point, no
        // texture - the grey boxes' flat colours - or a texture laid in world space)? Then the fight cannot be seen.
        // 0: drawn by the mesh's UV; 1: no texture; 2: world-tiled.
        static readonly Dictionary<int, int> textured = new Dictionary<int, int>();
        static readonly MaterialPropertyBlock block = new MaterialPropertyBlock();

        static bool Same(Tri p, Tri q, Vector3 at, List<Renderer> renderers)
        {
            if (p.mat != q.mat) return false;
            if (p.r != q.r && BlockColour(renderers[p.r]) != BlockColour(renderers[q.r])) return false;
            if (!textured.TryGetValue(p.mat, out int how))
            {
                var m = EditorUtility.InstanceIDToObject(p.mat) as Material;
                how = m == null ? 0
                    : m.shader != null && m.shader.name.IndexOf("WorldTiled", StringComparison.OrdinalIgnoreCase) >= 0 ? 2
                    : m.GetTexturePropertyNames().Any(n => m.GetTexture(n) != null) ? 0 : 1;
                textured[p.mat] = how;
            }
            return how != 0 || (UvAt(p, at) - UvAt(q, at)).sqrMagnitude < 1e-5f;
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

        static string Describe(Renderer r, Transform root)
        {
            var m = r.sharedMaterial;
            return PathOf(r.transform, root) + " [" + (m != null ? m.name : "-") + "]";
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
