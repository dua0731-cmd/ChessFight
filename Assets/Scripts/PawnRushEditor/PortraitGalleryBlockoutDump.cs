using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace ChessFight.PawnRush.Editor
{
    // The royal portrait gallery's grey-box written out for Blender (G0, seoungtest R1083,
    // ArtSource/PawnRush/PortraitGalleryModels/PLAN.md), made from RoyalVaultBlockoutDump. The section prefab is an empty root; PortraitGalleryBuilder builds the grey-box from code
    // when it wakes. This builds it once in edit mode (the prefab's contents loaded apart, never saved), walks what was built
    // and writes
    //   ArtSource/PawnRush/PortraitGalleryModels/pg_blockout.json
    // one entry an object: name, path, parent, active, its matrix in the section's frame (Unity: x east, y up, +z the way on,
    // metres, the entry's threshold at 0), what it draws (Unity's cube / cylinder / sphere, or a built mesh written once under
    // "meshes"), its material and colour, its collider and its components; and under "beats" the HUD's beat boxes
    // (PortraitGalleryBuilder.Beats), which pg_blockout.py sorts the objects into. Movers are written as built (the clock not
    // applied). Written again by itself after a compile when a PortraitGallery*.cs file is newer than the dump (not in Play,
    // not in batch runs), or from ChessFight > Pawn Rush > Portrait Gallery > Dump Blockout For Blender.
    [InitializeOnLoad]
    static class PortraitGalleryBlockoutDump
    {
        const string Prefab = "Assets/Prefabs/PawnRushSections/" + PortraitGallerySection.Id + ".prefab";
        const string Sources = "Assets/Scripts/PawnRush";
        const string Out = "ArtSource/PawnRush/PortraitGalleryModels/pg_blockout.json";

        static PortraitGalleryBlockoutDump()
        {
            if (Application.isBatchMode) return;
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                var root = Directory.GetCurrentDirectory();
                string json = Path.Combine(root, Out), sources = Path.Combine(root, Sources);
                if (!Directory.Exists(sources)) return;
                var newest = System.DateTime.MinValue;
                foreach (var f in Directory.GetFiles(sources, "PortraitGallery*.cs"))
                    if (File.GetLastWriteTimeUtc(f) > newest) newest = File.GetLastWriteTimeUtc(f);
                if (File.Exists(json) && File.GetLastWriteTimeUtc(json) >= newest) return;
                Dump();
            };
        }

        // Batch: Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.PortraitGalleryBlockoutDump.RunBatch
        // (on a copy of the project, as Tools/Run-PortraitGallery.ps1 does, so the open Editor is left alone).
        public static void RunBatch()
        {
            int code = 0;
            try { Dump(); }
            catch (System.Exception e) { Debug.LogException(e); code = 1; }
            EditorApplication.Exit(code);
        }

        [MenuItem("ChessFight/Pawn Rush/Portrait Gallery/Dump Blockout For Blender")]
        static void Dump()
        {
            var shell = PrefabUtility.LoadPrefabContents(Prefab);
            try
            {
                var gallery = shell.GetComponent<PortraitGallerySection>();
                if (gallery == null)
                {
                    Debug.LogWarning("[초상화 회랑 블록아웃] " + Prefab + "에 PortraitGallerySection이 없어 덤프하지 않았습니다.");
                    return;
                }
                PortraitGalleryBuilder.Build(gallery);
                if (!gallery.HasContent)
                {
                    Debug.LogWarning("[초상화 회랑 블록아웃] " + Prefab + "에서 회색 상자를 짓지 못해 덤프하지 않았습니다.");
                    return;
                }
                var text = Write(shell.transform);
                var path = Path.Combine(Directory.GetCurrentDirectory(), Out);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, text, new UTF8Encoding(false));
                Debug.Log("[초상화 회랑 블록아웃] " + Out + " 를 썼습니다 (Blender pg_blockout.py가 읽음).");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(shell);
            }
        }

        static string F(float v) => v.ToString("0.#####", CultureInfo.InvariantCulture);

        static string Esc(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"");

        static void Vec(StringBuilder sb, Vector3 v) =>
            sb.Append('[').Append(F(v.x)).Append(',').Append(F(v.y)).Append(',').Append(F(v.z)).Append(']');

        static string Write(Transform section)
        {
            var nodes = new List<Transform>();
            var index = new Dictionary<Transform, int>();
            var meshes = new List<Mesh>();
            var meshIndex = new Dictionary<Mesh, int>();
            void Walk(Transform t)
            {
                index[t] = nodes.Count;
                nodes.Add(t);
                foreach (Transform c in t) Walk(c);
            }
            foreach (Transform c in section) Walk(c);

            var toSection = section.worldToLocalMatrix;
            var sb = new StringBuilder();
            sb.Append("{\n \"section\": \"").Append(PortraitGallerySection.Id)
              .Append("\",\n \"frame\": \"Unity section-local: x east, y up, +z the way on, metres\",\n \"entry\": ");
            Vec(sb, PortraitGallerySection.Entry);
            sb.Append(",\n \"exit\": ");
            Vec(sb, PortraitGallerySection.Exit);
            sb.Append(",\n \"beats\": [\n");
            var beats = PortraitGalleryBuilder.Beats();
            for (int i = 0; i < beats.Length; i++)
            {
                sb.Append("  {\"name\": \"").Append(Esc(beats[i].name)).Append("\", \"min\": ");
                Vec(sb, beats[i].min);
                sb.Append(", \"max\": ");
                Vec(sb, beats[i].max);
                sb.Append(i + 1 < beats.Length ? "},\n" : "}\n");
            }
            sb.Append(" ],\n \"nodes\": [\n");
            for (int i = 0; i < nodes.Count; i++)
            {
                var t = nodes[i];
                var m = toSection * t.localToWorldMatrix;
                var path = new StringBuilder(t.name);
                for (var p = t.parent; p != null && p != section; p = p.parent) path.Insert(0, p.name + "/");
                sb.Append("  {\"name\": \"").Append(Esc(t.name)).Append("\", \"path\": \"").Append(Esc(path.ToString())).Append('"');
                sb.Append(", \"parent\": ").Append(t.parent != null && index.TryGetValue(t.parent, out int pi) ? pi : -1);
                sb.Append(", \"active\": ").Append(t.gameObject.activeSelf ? "true" : "false");
                sb.Append(", \"matrix\": [");
                for (int r = 0; r < 4; r++)
                    for (int c = 0; c < 4; c++)
                        sb.Append(r + c > 0 ? "," : "").Append(F(m[r, c]));
                sb.Append(']');
                var filter = t.GetComponent<MeshFilter>();
                var renderer = t.GetComponent<MeshRenderer>();
                if (filter != null && filter.sharedMesh != null)
                {
                    var mesh = filter.sharedMesh;
                    string kind = mesh.name == "Cube" ? "cube" : mesh.name == "Cylinder" ? "cylinder" : mesh.name == "Sphere" ? "sphere" : null;
                    if (kind == null)
                    {
                        if (!meshIndex.TryGetValue(mesh, out int mi)) { mi = meshes.Count; meshes.Add(mesh); meshIndex[mesh] = mi; }
                        kind = "mesh:" + mi;
                    }
                    sb.Append(", \"draws\": \"").Append(kind).Append('"');
                    if (renderer != null)
                    {
                        var mat = renderer.sharedMaterial;
                        sb.Append(", \"material\": \"").Append(mat != null ? Esc(mat.name) : "").Append('"');
                        if (mat != null && mat.HasProperty("_BaseColor"))
                        {
                            var col = mat.GetColor("_BaseColor");
                            sb.Append(", \"colour\": [").Append(F(col.r)).Append(',').Append(F(col.g)).Append(',').Append(F(col.b)).Append(',').Append(F(col.a)).Append(']');
                        }
                    }
                }
                var text = t.GetComponent<TextMesh>();
                if (text != null) sb.Append(", \"text\": \"").Append(Esc(text.text.Replace("\n", " "))).Append('"');
                var collider = t.GetComponent<Collider>();
                if (collider != null)
                    sb.Append(", \"collider\": \"").Append(collider.GetType().Name).Append(collider.isTrigger ? " trigger" : "").Append('"');
                var kinds = new List<string>();
                foreach (var comp in t.GetComponents<Component>())
                {
                    if (comp == null || comp is Transform || comp is MeshFilter || comp is MeshRenderer || comp is Collider) continue;
                    kinds.Add(comp.GetType().Name);
                }
                if (kinds.Count > 0) sb.Append(", \"components\": [\"").Append(string.Join("\", \"", kinds)).Append("\"]");
                sb.Append(i + 1 < nodes.Count ? "},\n" : "}\n");
            }
            sb.Append(" ],\n \"meshes\": [\n");
            for (int i = 0; i < meshes.Count; i++)
            {
                var mesh = meshes[i];
                sb.Append("  {\"name\": \"").Append(Esc(mesh.name)).Append("\", \"vertices\": [");
                var v = mesh.vertices;
                for (int k = 0; k < v.Length; k++)
                    sb.Append(k > 0 ? "," : "").Append(F(v[k].x)).Append(',').Append(F(v[k].y)).Append(',').Append(F(v[k].z));
                sb.Append("], \"triangles\": [");
                var tris = mesh.triangles;
                for (int k = 0; k < tris.Length; k++) sb.Append(k > 0 ? "," : "").Append(tris[k]);
                sb.Append(i + 1 < meshes.Count ? "]},\n" : "]}\n");
            }
            sb.Append(" ]\n}\n");
            return sb.ToString();
        }
    }
}
