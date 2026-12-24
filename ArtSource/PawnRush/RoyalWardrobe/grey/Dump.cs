// Builds the royal wardrobe's grey box and writes it: objects.json (one line an object) and meshes.bin.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using ChessFight.PawnRush;
using UnityEngine;

static class Dump
{
    static readonly CultureInfo C = CultureInfo.InvariantCulture;
    static string S(float v) => v.ToString("R", C);
    static string Row(float[] v) { var b = new StringBuilder("["); for (int i = 0; i < v.Length; i++) { if (i > 0) b.Append(','); b.Append(S(v[i])); } return b.Append(']').ToString(); }
    static string Q(string s) => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

    static void Main(string[] args)
    {
        string dir = args[0];
        double time = args.Length > 1 ? double.Parse(args[1], C) : 0.0;
        Directory.CreateDirectory(dir);
        var top = new GameObject("section");
        top.AddComponent<PawnRushSection>();
        RoyalWardrobeBuilder.Build(top.AddComponent<RoyalWardrobeSection>());
        // Every mover stands where it is at `time`.
        foreach (var m in top.GetComponentsInChildren<WardrobeMover>(true))
        {
            var t = m.transform;
            var home = t.localRotation;
            if (m.offset != null) t.localPosition += home * m.offset(time);
            if (m.turn != null) t.localRotation = home * m.turn(time);
            if (m.scale != null) t.localScale = m.scale(time);
        }
        var meshes = new Dictionary<Mesh, int>();
        var list = new List<Mesh>();
        using (var o = new StreamWriter(Path.Combine(dir, "objects.jsonl")))
        {
            void Walk(Transform t, string path, int root, List<string> roots)
            {
                var go = t.gameObject;
                string here = path.Length > 0 ? path + "/" + go.name : go.name;
                bool mover = go.GetComponent<WardrobeMover>() != null || go.GetComponent<Rigidbody>() != null || go.GetComponent<WardrobeSpray>() != null;
                string at = mover ? here : null;
                var filter = go.GetComponent<MeshFilter>();
                var renderer = go.GetComponent<MeshRenderer>();
                bool solid = false, trigger = false;
                foreach (var c in new[] { go.GetComponent<Collider>() }) if (c != null) { if (c.isTrigger) trigger = true; else solid = true; }
                int id = -1;
                if (filter != null && filter.sharedMesh != null)
                {
                    if (!meshes.TryGetValue(filter.sharedMesh, out id)) { id = list.Count; meshes[filter.sharedMesh] = id; list.Add(filter.sharedMesh); }
                }
                string mats = "";
                if (renderer != null) foreach (var m in renderer.sharedMaterials) mats += (mats.Length > 0 ? "|" : "") + (m != null ? m.name : "none");
                string box = "null";
                if (go.GetComponent<BoxCollider>() is BoxCollider b) box = "[" + Row(new[] { b.center.x, b.center.y, b.center.z }) + "," + Row(new[] { b.size.x, b.size.y, b.size.z }) + "]";
                bool climb = go.GetComponent<ChessFight.Gameplay.NoClimbSurface>() == null;
                o.WriteLine("{\"path\":" + Q(here) + ",\"name\":" + Q(go.name) + ",\"mesh\":" + id + ",\"mats\":" + Q(mats) + ",\"world\":" + Row(t.localToWorldMatrix.Rows)
                    + ",\"shown\":" + (renderer != null && renderer.enabled && go.activeInHierarchy ? "true" : "false") + ",\"solid\":" + (solid ? "true" : "false") + ",\"trigger\":" + (trigger ? "true" : "false")
                    + ",\"climb\":" + (climb ? "true" : "false") + ",\"floor\":" + (go.GetComponent<CourseFloor>() != null ? "true" : "false") + ",\"mover\":" + (mover ? "true" : "false")
                    + ",\"cue\":" + (go.GetComponent<VaultCue>() != null ? "true" : "false") + ",\"box\":" + box + "}");
                foreach (var c in t) Walk(c, here, root, roots);
            }
            foreach (var c in top.transform) foreach (var d in c) Walk(d, "", -1, new List<string>());
        }
        using (var w = new BinaryWriter(File.Create(Path.Combine(dir, "meshes.bin"))))
        {
            w.Write(list.Count);
            foreach (var m in list)
            {
                var name = Encoding.UTF8.GetBytes(m.name ?? "");
                w.Write(name.Length); w.Write(name);
                var v = m.vertices; var n = m.normals;
                w.Write(v.Length);
                foreach (var p in v) { w.Write(p.x); w.Write(p.y); w.Write(p.z); }
                w.Write(n.Length);
                foreach (var p in n) { w.Write(p.x); w.Write(p.y); w.Write(p.z); }
                w.Write(m.subMeshCount);
                for (int s = 0; s < m.subMeshCount; s++) { var t = m.GetTriangles(s); w.Write(t.Length); foreach (int i in t) w.Write(i); }
            }
        }
        Console.WriteLine("meshes " + list.Count);
    }
}
