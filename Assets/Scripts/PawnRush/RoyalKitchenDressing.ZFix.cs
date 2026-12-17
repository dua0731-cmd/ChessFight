using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1097 12-16 (the user: "왕국 주방 z-fighting 있는 곳 많아서 없게 고쳐"): faces of the kitchen's models that lie in one
    // plane over another face (of the same model, of another, or of a grey box still drawing) and draw differently there
    // flicker as the camera moves. RoyalKitchenZFight (editor, on the project copy) finds every such pair at several clock
    // times and writes, for each mesh, the triangles to stand forward and by how much (3 mm a layer: the smaller in front of
    // the larger, the model in front of the grey box) - Resources/RoyalKitchen/zfix.txt. Here, once the dressing is done
    // (models, far LOD halves, small-part culls, the cooks' props), each mesh named there is copied once with those
    // triangles moved (each on corners of its own, so its neighbours stay) and drawn instead. Only the picture: colliders
    // are the builder's and keep their own meshes. A mesh whose key (name, vertices, indices) no longer matches - its
    // model exported again since - is left as it is and named in the log: run the scan again
    // (Tools/Run-RoyalKitchen.ps1 -Shots -ZFix -Pick zf_none). The portrait gallery's way (PortraitGalleryDressing.ZFix).
    public sealed partial class RoyalKitchenDressing
    {
        public static bool ZFixOn = true;

        static readonly Action<RoyalKitchenDressing> ZFixed = d =>
        {
            if (ZFixOn) d.StartCoroutine(d.ApplyZFix());
            else d.StartCoroutine(d.SkipZFix());
        };

        // The range's coal beds (the grey box's burner discs, "RK burner" under the stock pots and "RK pan <n> burner" under
        // the pans, left drawn and painted by RoyalKitchenFx.Beds) lie with their tops on the hob model's plate and their
        // bottoms on the pots' and pans' bottoms. Pushing the hob forward would cover the beds the staging wants seen, so
        // the beds' pictures stand BurnerLift over the plate instead - always, not only with the pushes, so the scan that
        // writes zfix.txt sees them there. Pictures only: the discs carry no collider (YardKit.Solid.None); the fall onto
        // the burners is its own KillVolume.
        const float BurnerLift = .006f;

        static readonly Action<RoyalKitchenDressing> BurnersOffThePlate = d =>
        {
            var up = d.Kitchen.up * BurnerLift;
            foreach (var r in d.GetComponentsInChildren<MeshRenderer>(true))
            {
                string n = r.name;
                if (n == "RK burner" || (n.StartsWith("RK pan ", StringComparison.Ordinal) && n.EndsWith(" burner", StringComparison.Ordinal)))
                    r.transform.position += up;
            }
        };

        // the pushes are all in (or there are none to make): the editor's pictures and scan wait for it
        public bool ZFixDone { get; private set; }

        // The last of the dressing's mesh work, then done: the cradle rollers are cut out of the (pushed) cradle model
        // (RoyalKitchenDressing.Rollers.cs, R1097 12-17).
        void FinishZFix()
        {
            try { CutCradleRollers(); }
            catch (Exception e) { Debug.LogException(e, this); }
            ZFixDone = true;
        }

        // Pushes off: the same wait as ApplyZFix (the far halves and culls in), then the rest.
        IEnumerator SkipZFix()
        {
            for (int i = 0; i < 4; i++) yield return null;
            FinishZFix();
        }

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
            var asset = Resources.Load<TextAsset>("RoyalKitchen/zfix");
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

        IEnumerator ApplyZFix()
        {
            // after the far halves (.Lod), the small-far culls (two frames) and the cooks' props
            for (int i = 0; i < 4; i++) yield return null;
            var table = ZFixTable();
            if (table.Count == 0)
            {
                FinishZFix();
                yield break;
            }
            // spread over frames (about 6 ms of work a frame), so loading the section does not stop the game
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
            FinishZFix();
            var stale = new List<string>();
            foreach (var key in table.Keys) if (!used.Contains(key)) stale.Add(key);
            Debug.Log("[왕궁 주방 입히기] 겹친 면 앞으로: 메시 " + used.Count + "개, 삼각형 " + moved + "개, 렌더러 " + filters + "개, " + watch.ElapsedMilliseconds + " ms (" + frames + "프레임에 나눠)" +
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
