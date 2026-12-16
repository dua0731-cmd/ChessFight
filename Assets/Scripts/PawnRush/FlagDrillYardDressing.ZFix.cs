using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1080 12-16 (the user: "깃발 연무뜰 … z-fighting 있는 곳 많아서 없게 고쳐"): faces of the models that lie in one plane over
    // another face (of the same model, of another, or of a grey box still drawing) and draw differently there flicker as
    // the camera moves. FlagDrillYardZFight (editor, on the project copy) finds every such pair and writes, for each mesh,
    // the triangles to stand forward and by how much (3 mm a layer: the smaller in front of the larger, the model in front
    // of the grey box) - Resources/FlagDrillYard/zfix.txt. Here, once the dressing is done, each mesh named there ("M") is
    // copied once with those triangles moved (each on corners of its own, so its neighbours stay) and drawn by every copy
    // of that model instead; a grey box, or a model copy that must be pushed on its own ("R": found again by its place
    // under Content), is drawn from a copy of its mesh of its own. Only the picture: the models have no colliders and a
    // grey box's BoxCollider keeps its own size. The FBX of every "M" / "R" model must have Read/Write on (its .meta
    // isReadable: 1; zfix.txt names them on its "#" lines), or the game cannot copy it. A mesh whose key (name, vertices,
    // indices) no longer matches - its model exported again since - is left as it is and named in the log: run the scan
    // again (Tools/Run-FlagDrillYard.ps1 -Shots -ZFix). The portrait gallery's way (PortraitGalleryDressing.ZFix, R1083).
    // Play only: the Edit-mode dressed pictures (FlagDrillYardValidation -Dressed) show the models unpushed.
    public sealed partial class FlagDrillYardDressing
    {
        public static bool ZFixOn = true;

        static readonly Action<FlagDrillYardDressing> ZFixed = d =>
        {
            if (ZFixOn && Application.isPlaying) d.StartCoroutine(d.ApplyZFix());
            else d.ZFixDone = true;
        };

        // the pushes are all in (or there are none to make): the editor's scan waits for it
        public bool ZFixDone { get; private set; }

        public static string ZFixKey(Mesh m)
        {
            long indices = 0;
            for (int i = 0; i < m.subMeshCount; i++) indices += m.GetIndexCount(i);
            return m.name.Replace(' ', '_') + "|" + m.vertexCount + "|" + indices;
        }

        // A grey box (one of the builder's cubes) whose faces stand forward in a copy of its own mesh: its place under
        // Content ("i/j/k" sibling indices), its name and its mesh's vertex count - the box's collider is not touched.
        public static string ZFixBoxKey(MeshFilter f, string path) =>
            path + "|" + f.gameObject.name.Replace(' ', '_') + "|" + (f.sharedMesh != null ? f.sharedMesh.vertexCount : 0);

        static Dictionary<string, List<(int sub, int tri, Vector3 push)>> zfix, zfixBoxes;

        static Dictionary<string, List<(int, int, Vector3)>> ZFixTable()
        {
            if (zfix != null) return zfix;
            zfix = new Dictionary<string, List<(int, int, Vector3)>>();
            zfixBoxes = new Dictionary<string, List<(int, int, Vector3)>>();
            var asset = Resources.Load<TextAsset>("FlagDrillYard/zfix");
            if (asset == null) return zfix;
            List<(int, int, Vector3)> list = null;
            var c = CultureInfo.InvariantCulture;
            foreach (var raw in asset.text.Split('\n'))
            {
                var line = raw.Trim();
                if (line.StartsWith("M ", StringComparison.Ordinal)) zfix[line.Substring(2)] = list = new List<(int, int, Vector3)>();
                else if (line.StartsWith("R ", StringComparison.Ordinal)) zfixBoxes[line.Substring(2)] = list = new List<(int, int, Vector3)>();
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
            // after every zone's placing (the flag cloth and the people's props are made in the same pass)
            for (int i = 0; i < 3; i++) yield return null;
            var table = ZFixTable();
            if (table.Count == 0 && zfixBoxes.Count == 0)
            {
                ZFixDone = true;
                yield break;
            }
            // spread over frames (about 6 ms of work a frame), so loading the section does not stop the game
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var slice = System.Diagnostics.Stopwatch.StartNew();
            int frames = 1;
            var used = new HashSet<string>();
            // first the grey boxes and the model copies drawn from a mesh of their own ("R"), each found again by its
            // place under Content (a copy with nothing to push keeps its first mesh, and the shared pushes leave it alone)
            var own = new HashSet<MeshFilter>();
            var copies = new Dictionary<string, Mesh>();
            int boxes = 0;
            foreach (var kv in zfixBoxes)
            {
                if (slice.ElapsedMilliseconds > 6)
                {
                    watch.Stop();
                    yield return null;
                    frames++;
                    slice.Restart();
                    watch.Start();
                }
                var f = BoxAt(kv.Key);
                if (f == null || ZFixBoxKey(f, kv.Key.Substring(0, kv.Key.IndexOf('|'))) != kv.Key) continue;
                own.Add(f);
                used.Add(kv.Key);
                boxes++;
                if (kv.Value.Count == 0) continue;
                var mine = Shared(f.sharedMesh, kv.Value, copies);
                if (mine != null) f.sharedMesh = mine;
            }
            // then the models' meshes, every copy of each
            var made = new Dictionary<Mesh, Mesh>();
            int filters = 0, moved = 0;
            foreach (var mf in GetComponentsInChildren<MeshFilter>(true))
            {
                if (slice.ElapsedMilliseconds > 6)
                {
                    watch.Stop();
                    yield return null;
                    frames++;
                    slice.Restart();
                    watch.Start();
                }
                if (mf == null || own.Contains(mf)) continue;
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
            watch.Stop();
            ZFixDone = true;
            var stale = new List<string>();
            foreach (var key in table.Keys) if (!used.Contains(key)) stale.Add(key);
            foreach (var key in zfixBoxes.Keys) if (!used.Contains(key)) stale.Add(key);
            Debug.Log("[깃발 연무뜰 입히기] 겹친 면 앞으로: 메시 " + (used.Count - boxes) + "개, 삼각형 " + moved + "개, 렌더러 " + filters + "개, 회색 상자 · 따로 민 모델 " + boxes + "개(메시 " + copies.Count + "벌), " + watch.ElapsedMilliseconds + " ms (" + frames + "프레임에 나눠)" +
                      (stale.Count > 0 ? " — 맞는 메시 없음 " + stale.Count + "개(모델이 다시 내보내짐 · 검사 다시): " + string.Join(", ", stale.GetRange(0, Mathf.Min(8, stale.Count))) : ""));
        }

        // Copies with the same pushes on the same mesh (the timber rails, laid alike end over end) draw one mesh between
        // them.
        static Mesh Shared(Mesh src, List<(int sub, int tri, Vector3 push)> list, Dictionary<string, Mesh> copies)
        {
            var sig = new System.Text.StringBuilder().Append(src.GetInstanceID());
            foreach (var (sub, tri, push) in list)
                sig.Append(';').Append(sub).Append(',').Append(tri).Append(',').Append(push.x.ToString("R", CultureInfo.InvariantCulture))
                   .Append(',').Append(push.y.ToString("R", CultureInfo.InvariantCulture)).Append(',').Append(push.z.ToString("R", CultureInfo.InvariantCulture));
            string key = sig.ToString();
            if (!copies.TryGetValue(key, out var m)) copies[key] = m = Pushed(src, list);
            return m;
        }

        // The mesh filter at "i/j/k|name|vertices" (sibling indices from Content), or null.
        MeshFilter BoxAt(string key)
        {
            int bar = key.IndexOf('|');
            if (bar < 0) return null;
            var t = transform;
            foreach (var part in key.Substring(0, bar).Split('/'))
            {
                if (!int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i) || i < 0 || i >= t.childCount) return null;
                t = t.GetChild(i);
            }
            return t.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh != null && f.sharedMesh.isReadable ? f : null;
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
