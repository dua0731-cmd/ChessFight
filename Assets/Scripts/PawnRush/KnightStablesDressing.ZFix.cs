using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1072 12-16 (the user: "나이트 마구간 ... z-fighting 있는 곳 많아서 없게 고쳐"): faces of the models that lie in one
    // plane over another face (of the same model, of another, or of a grey box still drawing) and draw differently there
    // flicker as the camera moves. The portrait gallery's way (PortraitGalleryDressing.ZFix.cs, R1083): the scan
    // (KnightStablesValidation -ksZFix on the project copy, Tools/Run-KnightStables.ps1 -Dressed -ZFix) writes, for each
    // mesh, the triangles to stand forward and by how much (3 mm a layer: the smaller in front of the larger, the model in
    // front of the grey box) - Resources/KnightStables/zfix.txt. Here, at the end of DressNow (models, far LOD halves,
    // walls), each mesh named there is copied once with those triangles moved (each on corners of its own, so its
    // neighbours stay) and drawn instead. Only the picture: colliders keep their own meshes. A mesh whose key (name,
    // vertices, indices) no longer matches - its model exported again since - is left as it is and named in the log: run
    // the scan again.
    public sealed partial class KnightStablesDressing
    {
        // Off: the models as exported (the scan that writes the pushes turns it off: Unity's -ksZFix).
        public static bool ZFixOn = true;
        public const string ZFixResource = Folder + "zfix";

        static Dictionary<string, List<(int sub, int tri, Vector3 push)>> zfix;

        static Dictionary<string, List<(int, int, Vector3)>> ZFixTable()
        {
            if (zfix != null) return zfix;
            zfix = new Dictionary<string, List<(int, int, Vector3)>>();
            var asset = Resources.Load<TextAsset>(ZFixResource);
            if (asset == null) return zfix;
            List<(int, int, Vector3)> list = null;
            var c = CultureInfo.InvariantCulture;
            foreach (var raw in asset.text.Split('\n'))
            {
                var line = raw.Trim();
                if (line.StartsWith("M ", StringComparison.Ordinal)) zfix[line.Substring(2)] = list = new List<(int, int, Vector3)>();
                else if (line.StartsWith("T ", StringComparison.Ordinal) && list != null)
                {
                    var w = line.Split(' ');
                    if (w.Length < 6) continue;
                    list.Add((int.Parse(w[1], c), int.Parse(w[2], c), new Vector3(float.Parse(w[3], c), float.Parse(w[4], c), float.Parse(w[5], c))));
                }
            }
            return zfix;
        }

        // the same key the scan writes (PortraitGalleryZFight uses the gallery's: name, vertices, indices)
        static string ZFixKey(Mesh m) => PortraitGalleryDressing.ZFixKey(m);

        void ApplyZFix()
        {
            if (!ZFixOn || ZFixArg()) return;
            var table = ZFixTable();
            if (table.Count == 0) return;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var made = new Dictionary<Mesh, Mesh>();
            var used = new HashSet<string>();
            int filters = 0, moved = 0;
            foreach (var mf in GetComponentsInChildren<MeshFilter>(true))
            {
                var src = mf.sharedMesh;
                if (src == null) continue;
                if (!made.TryGetValue(src, out var fixedMesh))
                {
                    string key = ZFixKey(src);
                    fixedMesh = table.TryGetValue(key, out var list) && src.isReadable ? Pushed(src, list) : null;
                    if (fixedMesh != null) { used.Add(key); moved += list.Count; }
                    made[src] = fixedMesh;
                }
                if (fixedMesh == null) continue;
                mf.sharedMesh = fixedMesh;
                filters++;
            }
            var stale = new List<string>();
            foreach (var key in table.Keys) if (!used.Contains(key)) stale.Add(key);
            Debug.Log("[나이트 마구간 입히기] 겹친 면 앞으로: 메시 " + used.Count + "개, 삼각형 " + moved + "개, 렌더러 " + filters + "개, " + watch.ElapsedMilliseconds + " ms" +
                      (stale.Count > 0 ? " — 맞는 메시 없음 " + stale.Count + "개(모델이 다시 내보내짐 · 검사 다시): " + string.Join(", ", stale.GetRange(0, Mathf.Min(8, stale.Count))) : ""));
        }

        // The grey-box pieces still drawn are built meshes the scan cannot key (one cube mesh for many pieces), so they are
        // set apart here, by their boxes: where a face of one lies in the plane of another's face, facing the same way, over
        // 5 cm² or more (a forge stair's side on the yard's edge, a catwalk in a roof landing, a parapet's foot on the
        // bridge, a top piece's sides on its mass), the smaller of the two faces stands 3 mm out - its box grows that much
        // on that side, a copy of its mesh drawn instead. Only the picture: colliders, sizes and the way are the builder's.
        // Moving pieces and covered ones are left out. Before ApplyZFix, so the scan that writes the models' pushes sees it.
        const float GreyLayer = .003f;

        void SpreadGreyBoxes(List<Host> hosts)
        {
            if (!ZFixOn) return;
            // One round. Looking again (a top's 1 cm side stood out onto a parapet's that stood out too) only moved the meeting
            // elsewhere - a top's foot onto the exit arch's post (12-16): those 1 cm strips stay, under the stones' skin.
            var (pieces, faces, lifted, stuck) = SpreadOnce(hosts, true);
            if (faces > 0 || stuck > 0) Debug.Log("[나이트 마구간 입히기] 같은 면에 겹친 회색 상자 " + pieces + "번 3 mm 띄움(면 " + faces + "개, 모델 바닥 위 얇은 표시 " + lifted + "개)" +
                                                  (stuck > 0 ? " · 상자가 아니라 못 띄움 " + stuck : ""));
        }

        (int pieces, int faces, int lifted, int stuck) SpreadOnce(List<Host> hosts, bool lifts)
        {
            var toUs = transform.worldToLocalMatrix;
            // each piece's flat faces square to the section's axes: (direction 0..5 = +x -x +y -y +z -z, plane, rect on the
            // other two axes); a box has six, a ramp its sides and foot
            var pieces = new List<(Host h, bool box, List<(int dir, float plane, Vector4 rect)> faces)>();
            foreach (var h in hosts)
            {
                if (h.covered || h.moving || h.filter == null || h.filter.sharedMesh == null || !h.renderer.enabled) continue;
                var mesh = h.filter.sharedMesh;
                if (!mesh.isReadable || mesh.vertexCount > 200) continue;
                var m = toUs * h.renderer.transform.localToWorldMatrix;   // a sloped piece too: its sides may still be square
                var flat = AxisFaces(mesh, m);
                // under the clock tower's stones (KnightStablesDressing.Walls.cs): its top lies under the slabs 3 mm up -
                // never stood out to meet them (its sides stand out under the stones, its foot as any)
                if (IsWallMortar(h.material)) flat.RemoveAll(f => f.dir == 2);
                if (flat.Count > 0) pieces.Add((h, mesh.vertexCount <= 24, flat));
            }
            const float Eps = .002f, MinArea = .0005f;
            var grow = new Dictionary<int, HashSet<(int axis, int sign)>>();
            int stuck = 0;
            for (int i = 0; i < pieces.Count; i++)
                for (int j = i + 1; j < pieces.Count; j++)
                    foreach (var fa in pieces[i].faces)
                        foreach (var fb in pieces[j].faces)
                        {
                            if (fa.dir != fb.dir || Mathf.Abs(fa.plane - fb.plane) > Eps) continue;
                            float s0 = Mathf.Max(fa.rect.x, fb.rect.x), s1 = Mathf.Min(fa.rect.y, fb.rect.y);
                            float t0 = Mathf.Max(fa.rect.z, fb.rect.z), t1 = Mathf.Min(fa.rect.w, fb.rect.w);
                            if (s1 - s0 < Eps || t1 - t0 < Eps || (s1 - s0) * (t1 - t0) < MinArea) continue;
                            float areaA = (fa.rect.y - fa.rect.x) * (fa.rect.w - fa.rect.z), areaB = (fb.rect.y - fb.rect.x) * (fb.rect.w - fb.rect.z);
                            // the smaller face stands out; only a box can (a ramp or a wedge has no one side to move)
                            int small = areaA <= areaB ? i : j, other = small == i ? j : i;
                            if (!CanGrow(pieces[small].h, pieces[small].box, fa.dir / 2)) small = other;
                            if (!CanGrow(pieces[small].h, pieces[small].box, fa.dir / 2)) { stuck++; continue; }
                            if (!grow.TryGetValue(small, out var set)) grow[small] = set = new HashSet<(int, int)>();
                            set.Add((fa.dir / 2, fa.dir % 2 == 0 ? 1 : -1));
                        }
            // A thin flat picture (a ring line, a rest mark: 2 cm or less) lying on a model's floor - the model's top within
            // 4 mm of its own, the model over it - is meant to show on it: its top stands 9 mm over the model's top (the model's own faces may stand up to 6 mm up).
            var greyRenderers = new HashSet<Renderer>();
            foreach (var h in hosts) greyRenderers.Add(h.renderer);
            var floors = new List<Bounds>();
            foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
                if (!greyRenderers.Contains(r) && r.enabled && r.bounds.size.y < 1.5f && r.bounds.size.x * r.bounds.size.z > 1f) floors.Add(r.bounds);
            var lift = new Dictionary<int, float>();
            for (int i = 0; i < pieces.Count; i++)
            {
                if (!pieces[i].box) continue;
                var wb = pieces[i].h.renderer.bounds;
                if (wb.size.y > .02f || !CanGrow(pieces[i].h, true, 1)) continue;
                float top = wb.max.y, need = 0f;
                foreach (var f in floors)
                {
                    if (Mathf.Abs(f.max.y - top) > .004f || f.max.x < wb.min.x || f.min.x > wb.max.x || f.max.z < wb.min.z || f.min.z > wb.max.z) continue;
                    need = Mathf.Max(need, f.max.y + 3f * GreyLayer - top);   // three layers: the floor itself may be pushed up two (ApplyZFix)
                }
                if (need > 1e-4f && lifts) lift[i] = Mathf.Min(need, .015f);
            }
            foreach (var kv in lift)
            {
                if (!grow.TryGetValue(kv.Key, out var set)) grow[kv.Key] = set = new HashSet<(int, int)>();
                set.Add((1, 1));
            }
            int faces = 0;
            foreach (var kv in grow)
            {
                var h = pieces[kv.Key].h;
                var src = h.filter.sharedMesh;
                if (!src.isReadable) continue;
                var mesh = Instantiate(src);
                mesh.name = src.name + " (apart)";
                var v = new List<Vector3>();
                mesh.GetVertices(v);
                var t = h.renderer.transform;
                foreach (var (axis, sign) in kv.Value)
                {
                    var dirUs = Vector3.zero;
                    dirUs[axis] = sign;
                    float by = axis == 1 && sign > 0 && lift.TryGetValue(kv.Key, out float up) ? Mathf.Max(up, GreyLayer) : GreyLayer;
                    var local = t.InverseTransformVector(transform.TransformDirection(dirUs) * by);
                    var along = local.normalized;
                    float most = float.MinValue;
                    foreach (var p in v) most = Mathf.Max(most, Vector3.Dot(p, along));
                    float tol = Mathf.Max(1e-5f, local.magnitude * .01f);
                    for (int k = 0; k < v.Count; k++)
                        if (Vector3.Dot(v[k], along) > most - tol) v[k] += local;
                    faces++;
                }
                mesh.SetVertices(v);
                mesh.RecalculateBounds();
                h.filter.sharedMesh = mesh;
            }
            return (grow.Count, faces, lift.Count, stuck);
        }

        // A box can stand out along the section's axis when that axis is one of its own (a box pitched about x still can along x).
        bool CanGrow(Host h, bool box, int axis)
        {
            if (!box) return false;
            var dirUs = Vector3.zero;
            dirUs[axis] = 1f;
            var local = h.renderer.transform.InverseTransformDirection(transform.TransformDirection(dirUs));
            return Mathf.Max(Mathf.Abs(local.x), Mathf.Abs(local.y), Mathf.Abs(local.z)) > .999f;
        }

        // The mesh's flat faces square to the axes in frame m: triangles of one direction and plane (to 1 mm) merged
        // into the rect that holds them.
        static List<(int dir, float plane, Vector4 rect)> AxisFaces(Mesh mesh, Matrix4x4 m)
        {
            var v = mesh.vertices;
            var w = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++) w[i] = m.MultiplyPoint3x4(v[i]);
            var merged = new Dictionary<(int, int), (float plane, Vector4 rect)>();
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                if (mesh.GetTopology(s) != MeshTopology.Triangles) continue;
                var t = mesh.GetTriangles(s);
                for (int k = 0; k + 2 < t.Length; k += 3)
                {
                    Vector3 a = w[t[k]], b = w[t[k + 1]], c = w[t[k + 2]];
                    var n = Vector3.Cross(b - a, c - a);
                    float len = n.magnitude;
                    if (len < 1e-6f) continue;
                    n /= len;
                    int axis = -1;
                    for (int q = 0; q < 3; q++) if (Mathf.Abs(n[q]) > .999f) axis = q;
                    if (axis < 0) continue;
                    int dir = axis * 2 + (n[axis] > 0f ? 0 : 1);
                    int u = (axis + 1) % 3, x = (axis + 2) % 3;
                    float plane = (a[axis] + b[axis] + c[axis]) / 3f;
                    var rect = new Vector4(Mathf.Min(a[u], Mathf.Min(b[u], c[u])), Mathf.Max(a[u], Mathf.Max(b[u], c[u])),
                                           Mathf.Min(a[x], Mathf.Min(b[x], c[x])), Mathf.Max(a[x], Mathf.Max(b[x], c[x])));
                    var key = (dir, Mathf.RoundToInt(plane * 1000f));
                    if (merged.TryGetValue(key, out var had))
                        rect = new Vector4(Mathf.Min(had.rect.x, rect.x), Mathf.Max(had.rect.y, rect.y), Mathf.Min(had.rect.z, rect.z), Mathf.Max(had.rect.w, rect.w));
                    merged[key] = (plane, rect);
                }
            }
            var list = new List<(int, float, Vector4)>();
            foreach (var kv in merged) list.Add((kv.Key.Item1, kv.Value.plane, kv.Value.rect));
            return list;
        }

        static bool ZFixArg()
        {
            if (!ChessFight.Network.TestSwitch.Allowed(Debug.isDebugBuild)) return false;   // R1226
            foreach (var a in Environment.GetCommandLineArgs())
                if (string.Equals(a, "-ksZFix", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        static Mesh Pushed(Mesh src, List<(int sub, int tri, Vector3 push)> list)
        {
            var m = Instantiate(src);
            m.name = src.name + " (zfix)";
            var pos = new List<Vector3>(); m.GetVertices(pos);
            var nrm = new List<Vector3>(); m.GetNormals(nrm);
            var tan = new List<Vector4>(); m.GetTangents(tan);
            var col = new List<Color>(); m.GetColors(col);
            int n0 = pos.Count;
            bool hasN = nrm.Count == n0, hasT = tan.Count == n0, hasC = col.Count == n0;
            var uvs = new List<Vector4>[8];
            for (int c = 0; c < 8; c++)
            {
                var attr = (UnityEngine.Rendering.VertexAttribute)((int)UnityEngine.Rendering.VertexAttribute.TexCoord0 + c);
                if (!m.HasVertexAttribute(attr)) continue;
                uvs[c] = new List<Vector4>();
                m.GetUVs(c, uvs[c]);
                if (uvs[c].Count != n0) uvs[c] = null;
            }
            var subs = new int[m.subMeshCount][];
            for (int s = 0; s < subs.Length; s++) subs[s] = m.GetTriangles(s);
            var copies = new Dictionary<(int, Vector3), int>();
            foreach (var (sub, tri, push) in list)
            {
                if (sub >= subs.Length || tri * 3 + 2 >= subs[sub].Length) continue;
                for (int k = 0; k < 3; k++)
                {
                    int at = subs[sub][tri * 3 + k];
                    if (at >= n0) continue;
                    if (!copies.TryGetValue((at, push), out int copy))
                    {
                        copy = pos.Count;
                        copies[(at, push)] = copy;
                        pos.Add(pos[at] + push);
                        if (hasN) nrm.Add(nrm[at]);
                        if (hasT) tan.Add(tan[at]);
                        if (hasC) col.Add(col[at]);
                        for (int c = 0; c < 8; c++) if (uvs[c] != null) uvs[c].Add(uvs[c][at]);
                    }
                    subs[sub][tri * 3 + k] = copy;
                }
            }
            if (pos.Count > 65535) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(pos);
            if (hasN) m.SetNormals(nrm);
            if (hasT) m.SetTangents(tan);
            if (hasC) m.SetColors(col);
            for (int c = 0; c < 8; c++) if (uvs[c] != null) m.SetUVs(c, uvs[c]);
            for (int s = 0; s < subs.Length; s++) m.SetTriangles(subs[s], s, false);
            m.RecalculateBounds();
            m.UploadMeshData(false);
            return m;
        }
    }
}
