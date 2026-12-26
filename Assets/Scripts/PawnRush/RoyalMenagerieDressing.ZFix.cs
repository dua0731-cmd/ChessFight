using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1121 12-21 (the user: "z-fighting 점검 해주고"): the royal menagerie's copy of the clock tower's fix below, reading
    // Resources/RoyalMenagerie/zfix.txt (RoyalMenagerieZFight; Tools/Run-RoyalMenagerie.ps1 -Play -ZFix). As it was:
    // R1098 12-16 (the user: "왕의 시계탑 … z-fighting 있는 곳 많아서 없게 고쳐"): faces of the models that lie in one plane
    // over another face (of the same model, of another, or of a grey box still drawing) and draw differently there flicker
    // as the camera moves. The portrait gallery's fix (PortraitGalleryDressing.ZFix, R1083 12-16) for the clock tower:
    // RoyalMenagerieZFight (editor, on the project copy) finds every such pair and writes, for each mesh, the triangles to
    // stand forward and by how much (3 mm a layer: the smaller in front of the larger, the model in front of the grey box) -
    // Resources/RoyalClockTower/zfix.txt. Here, once the dressing is done (models, far LOD halves, the small-part cull),
    // each mesh named there is copied once with those triangles moved (each on corners of its own, so its neighbours stay)
    // and drawn instead. Only the picture: colliders are the builder's and keep their own meshes. A mesh whose key (name,
    // vertices, indices) no longer matches - its model exported again since - is left as it is and named in the log: run
    // the scan again (Tools/Run-RoyalClockTower.ps1 -Shots -ZFix -Pick zf_none).
    public sealed partial class RoyalMenagerieDressing
    {
        public static bool ZFixOn = true;

        static readonly Action<RoyalMenagerieDressing> ZFixed = d =>
        {
            if (ZFixOn) d.StartCoroutine(d.ApplyZFix());
            else d.ZFixDone = true;
        };

        // R1121 12-21: the grey water the scan cannot push (builder pictures, not FBX) - the pond's 4 m water slices and the
        // waterfall's sheets overlap their neighbours in one plane: every other one a layer (4 mm) up / out.
        static readonly Action<RoyalMenagerieDressing> GreyWaterApart = d =>
        {
            if (!ZFixOn) return;
            var frame = d.transform.Find(RoyalMenagerieBuilder.FrameName);
            if (frame == null) return;
            foreach (var (group, piece, up) in new[] { ("RM pond's water (pictures)", "RM pond's water", true), ("RM waterfall pool", "RM waterfall", false) })
            {
                var g = frame.Find(group);
                if (g == null) continue;
                int n = 0;
                foreach (Transform c in g)
                {
                    if (c.name != piece) continue;
                    if (n++ % 2 == 1) c.localPosition += (up ? Vector3.up : c.localRotation * Vector3.forward) * .004f;
                }
            }
        };

        // the pushes are all in (or there are none to make): the editor's pictures and scan wait for it
        public bool ZFixDone { get; private set; }

        public static string ZFixKey(Mesh m)
        {
            long indices = 0;
            for (int i = 0; i < m.subMeshCount; i++) indices += m.GetIndexCount(i);
            return m.name.Replace(' ', '_') + "|" + m.vertexCount + "|" + indices;
        }

        static Dictionary<string, List<(int sub, int tri, Vector3 push)>> zfix;

        static Dictionary<string, List<(int, int, Vector3)>> ZFixTable()
        {
            if (zfix != null) return zfix;
            zfix = new Dictionary<string, List<(int, int, Vector3)>>();
            var asset = Resources.Load<TextAsset>("RoyalMenagerie/zfix");
            if (asset == null) return zfix;
            List<(int, int, Vector3)> list = null;
            foreach (var raw in asset.text.Split('\n'))
            {
                var line = raw.Trim();
                if (line.StartsWith("M ", StringComparison.Ordinal)) zfix[line.Substring(2)] = list = new List<(int, int, Vector3)>();
                else if (line.StartsWith("T ", StringComparison.Ordinal) && list != null)
                {
                    var w = line.Split(' ');
                    if (w.Length < 6) continue;
                    var c = CultureInfo.InvariantCulture;
                    list.Add((int.Parse(w[1], c), int.Parse(w[2], c), new Vector3(float.Parse(w[3], c), float.Parse(w[4], c), float.Parse(w[5], c))));
                }
            }
            return zfix;
        }

        IEnumerator ApplyZFix()
        {
            // after the far halves (.Lod) and the small-part cull (two frames after the dressing)
            for (int i = 0; i < 4; i++) yield return null;
            var table = ZFixTable();
            if (table.Count == 0)
            {
                ZFixDone = true;
                yield break;
            }
            // spread over frames (about 6 ms of work a frame), so loading the section does not stop the game for a second
            var watch = new System.Diagnostics.Stopwatch();
            var slice = System.Diagnostics.Stopwatch.StartNew();
            int frames = 1;
            var made = new Dictionary<Mesh, Mesh>();
            var used = new HashSet<string>();
            int filters = 0, moved = 0;
            foreach (var mf in GetComponentsInChildren<MeshFilter>(true))
            {
                if (slice.ElapsedMilliseconds > 6)
                {
                    watch.Stop();
                    yield return null;
                    frames++;
                    slice.Restart();
                }
                watch.Start();
                if (mf == null) continue;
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
            ZFixDone = true;
            var stale = new List<string>();
            foreach (var key in table.Keys) if (!used.Contains(key)) stale.Add(key);
            Debug.Log("[왕실 동물원 입히기] 겹친 면 앞으로: 메시 " + used.Count + "개, 삼각형 " + moved + "개, 렌더러 " + filters + "개, " + watch.ElapsedMilliseconds + " ms (" + frames + "프레임에 나눠)" +
                      (stale.Count > 0 ? " — 맞는 메시 없음 " + stale.Count + "개(모델이 다시 내보내짐 · 검사 다시): " + string.Join(", ", stale.GetRange(0, Mathf.Min(8, stale.Count))) : ""));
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
