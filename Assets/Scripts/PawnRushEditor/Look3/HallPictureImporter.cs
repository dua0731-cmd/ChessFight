// JY's look (2026-12-27): reads a hall picture (.cfhall), one merged still model with its light at the corners, written by
// ArtSource/PawnRush/GrandStairHall/look3/e_pack.py. The repository keeps the small file; Unity keeps the meshes it makes from it.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush.Editor
{
    [ScriptedImporter(4, "cfhall")]
    public sealed class HallPictureImporter : ScriptedImporter
    {
        [Serializable] class Part { public string mat; public int start, count; }
        [Serializable] class Cell { public string name; public int verts, tris; public Part[] subs; public float[] origin, min, max; public float step; public int[] pos, nor, col, uv, luv, light, index; }
        [Serializable] class Head { public int version; public Cell[] chunks; }

        [StructLayout(LayoutKind.Sequential)]
        struct Corner
        {
            public Vector3 At;
            public short Nx, Ny, Nz, Piece;
            public byte Open, Worn, Spare, InPicture;
            public ushort U, V, PlaceU, PlaceV, LightR, LightG, LightB, Sun;
        }

        static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm16, 4),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float16, 2),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.UNorm16, 2),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord2, VertexAttributeFormat.Float16, 4),
        };

        public override void OnImportAsset(AssetImportContext ctx)
        {
            byte[] file = File.ReadAllBytes(ctx.assetPath);
            if (Encoding.ASCII.GetString(file, 0, 4) != "CFH1") { ctx.LogImportError("Not a hall picture: " + ctx.assetPath); return; }
            int headLength = BitConverter.ToInt32(file, 4), start = 8 + headLength;
            var head = JsonUtility.FromJson<Head>(Encoding.UTF8.GetString(file, 8, headLength));
            var root = new GameObject(Path.GetFileNameWithoutExtension(ctx.assetPath));
            string folder = Path.GetDirectoryName(ctx.assetPath).Replace('\\', '/');
            var materials = new Dictionary<string, Material>();
            foreach (var cell in head.chunks)
            {
                var mesh = Build(cell, file, start);
                ctx.AddObjectToAsset(cell.name, mesh);
                var part = new GameObject(cell.name);
                part.transform.SetParent(root.transform, false);
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = part.AddComponent<MeshRenderer>();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = true;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                renderer.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
                var names = new List<string>();
                foreach (var s in cell.subs) names.Add(s.mat);
                foreach (var s in cell.subs) if (Strips(s.mat)) names.Add(s.mat + "Far");
                var set = new Material[names.Count];
                for (int k = 0; k < set.Length; k++)
                {
                    string at = folder + "/" + names[k].Replace("M3_", "Hall3_") + ".mat";
                    if (!materials.TryGetValue(at, out var m))
                    {
                        m = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(at);
                        if (m == null) ctx.DependsOnSourceAsset(at);          // read again once it is there
                        materials[at] = m;
                    }
                    set[k] = m;
                }
                renderer.sharedMaterials = set;
                Mirror(ctx, cell, file, start, root.transform, folder);
            }
            ctx.AddObjectToAsset("hall", root);
            ctx.SetMainObject(root);
        }

        // The polished floors once more, on their own, for the pass that adds what they mirror.
        static void Mirror(AssetImportContext ctx, Cell c, byte[] file, int start, Transform root, string folder)
        {
            int count = 0;
            foreach (var p in c.subs) if (Polished(p.mat)) count += p.count;
            if (count == 0) return;
            int[] pos = Ints(Read(file, start, c.pos)), index = Ints(Read(file, start, c.index));
            ushort[] nor = Shorts(Read(file, start, c.nor)), joints = Shorts(Read(file, start, c.light));
            byte[] col = Read(file, start, c.col);
            for (int i = 1; i < index.Length; i++) index[i] += index[i - 1];
            var at = new List<Vector3>();
            var face = new List<Vector4>();
            var joint = new List<Vector4>();                                            // how far the slab's joints are, on its four sides
            var corners = new List<int>(count);
            var made = new Dictionary<int, int>();
            foreach (var p in c.subs)
            {
                if (!Polished(p.mat)) continue;
                for (int i = p.start; i < p.start + p.count; i += 3)
                {
                    if ((short)nor[index[i] * 4 + 1] < 16384 && (short)nor[index[i + 1] * 4 + 1] < 16384 && (short)nor[index[i + 2] * 4 + 1] < 16384) continue;   // only what lies flat
                    for (int k = 0; k < 3; k++)
                    {
                        int v = index[i + k];
                        if (!made.TryGetValue(v, out int to))
                        {
                            made[v] = to = at.Count;
                            at.Add(new Vector3(c.origin[0] + pos[v * 3] * c.step, c.origin[1] + pos[v * 3 + 1] * c.step, c.origin[2] + pos[v * 3 + 2] * c.step));
                            face.Add(new Vector4((short)nor[v * 4], (short)nor[v * 4 + 1], (short)nor[v * 4 + 2], (short)nor[v * 4 + 3]) / 32767f);
                            joint.Add(col[v * 4 + 3] < 128 ? Vector4.one : new Vector4(Mathf.HalfToFloat(joints[v * 4]), Mathf.HalfToFloat(joints[v * 4 + 1]), Mathf.HalfToFloat(joints[v * 4 + 2]), Mathf.HalfToFloat(joints[v * 4 + 3])));
                        }
                        corners.Add(to);
                    }
                }
            }
            if (corners.Count == 0) return;
            var mesh = new Mesh { name = c.name + " mirror", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertexBufferParams(at.Count, new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord2, VertexAttributeFormat.Float32, 4));
            var rows = new float[at.Count * 11];
            for (int i = 0; i < at.Count; i++) { rows[i * 11] = at[i].x; rows[i * 11 + 1] = at[i].y; rows[i * 11 + 2] = at[i].z; for (int k = 0; k < 4; k++) { rows[i * 11 + 3 + k] = face[i][k]; rows[i * 11 + 7 + k] = joint[i][k]; } }
            mesh.SetVertexBufferData(rows, 0, 0, rows.Length);
            mesh.SetIndices(corners, MeshTopology.Triangles, 0);
            mesh.RecalculateBounds();
            UnityEditor.MeshUtility.Optimize(mesh);
            mesh.UploadMeshData(true);
            ctx.AddObjectToAsset(mesh.name, mesh);
            var part = new GameObject(mesh.name);
            part.transform.SetParent(root, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
            string material = folder + "/Hall3_Mirror.mat";
            renderer.sharedMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(material);
            if (renderer.sharedMaterial == null) ctx.DependsOnSourceAsset(material);
        }

        static bool Polished(string mat) => mat == "M3_Floor" || mat == "M3_Way" || mat == "M3_InlayNavy" || mat == "M3_InlayViolet";

        /// <summary>Thin strips are there twice, near and far (see Look3Strip in the shader).</summary>
        static bool Strips(string mat) => mat.EndsWith("Thin", StringComparison.Ordinal);

        static Mesh Build(Cell c, byte[] file, int start)
        {
            int[] pos = Ints(Read(file, start, c.pos)), index = Ints(Read(file, start, c.index));
            ushort[] nor = Shorts(Read(file, start, c.nor)), uv = Shorts(Read(file, start, c.uv)), place = Shorts(Read(file, start, c.luv)), light = Shorts(Read(file, start, c.light));
            byte[] col = Read(file, start, c.col);
            var corners = new Corner[c.verts];
            for (int i = 0; i < c.verts; i++)
            {
                corners[i] = new Corner
                {
                    At = new Vector3(c.origin[0] + pos[i * 3] * c.step, c.origin[1] + pos[i * 3 + 1] * c.step, c.origin[2] + pos[i * 3 + 2] * c.step),
                    Nx = (short)nor[i * 4], Ny = (short)nor[i * 4 + 1], Nz = (short)nor[i * 4 + 2], Piece = (short)nor[i * 4 + 3],
                    Open = col[i * 4], Worn = col[i * 4 + 1], Spare = col[i * 4 + 2], InPicture = col[i * 4 + 3],
                    U = uv[i * 2], V = uv[i * 2 + 1], PlaceU = place[i * 2], PlaceV = place[i * 2 + 1],
                    LightR = light[i * 4], LightG = light[i * 4 + 1], LightB = light[i * 4 + 2], Sun = light[i * 4 + 3],
                };
            }
            for (int i = 1; i < index.Length; i++) index[i] += index[i - 1];
            var mesh = new Mesh { name = c.name };
            mesh.SetVertexBufferParams(c.verts, Layout);
            mesh.SetVertexBufferData(corners, 0, 0, c.verts);
            var parts = new List<(int start, int count)>();
            foreach (var s in c.subs) parts.Add((s.start, s.count));
            int whole = index.Length;
            foreach (var s in c.subs) if (Strips(s.mat)) { parts.Add((whole, s.count)); whole += s.count; }
            var all = new int[whole];
            Array.Copy(index, all, index.Length);
            for (int k = c.subs.Length, n = 0; k < parts.Count; k++) { while (!Strips(c.subs[n].mat)) n++; Array.Copy(index, c.subs[n].start, all, parts[k].start, parts[k].count); n++; }
            mesh.SetIndexBufferParams(whole, IndexFormat.UInt32);
            mesh.SetIndexBufferData(all, 0, 0, whole);
            var low = new Vector3(c.min[0], c.min[1], c.min[2]);
            var high = new Vector3(c.max[0], c.max[1], c.max[2]);
            var box = new Bounds((low + high) / 2, high - low);
            mesh.subMeshCount = parts.Count;
            for (int k = 0; k < parts.Count; k++)
                mesh.SetSubMesh(k, new SubMeshDescriptor(parts[k].start, parts[k].count), MeshUpdateFlags.DontValidateIndices);
            mesh.bounds = box;
            UnityEditor.MeshUtility.Optimize(mesh);
            mesh.UploadMeshData(true);
            return mesh;
        }

        // Each block: numbers' first bytes together, then their second bytes and so on, deflated.
        static byte[] Read(byte[] file, int start, int[] block)
        {
            int packed = block[1], length = block[2], width = block[3], n = length / width;
            var planes = new byte[length];
            using (var s = new DeflateStream(new MemoryStream(file, start + block[0], packed), CompressionMode.Decompress))
            {
                int at = 0;
                while (at < length) { int got = s.Read(planes, at, length - at); if (got <= 0) throw new InvalidDataException("hall picture cut short"); at += got; }
            }
            if (width == 1) return planes;
            var bytes = new byte[length];
            for (int b = 0; b < width; b++) for (int i = 0, from = b * n, to = b; i < n; i++, to += width) bytes[to] = planes[from + i];
            return bytes;
        }

        static int[] Ints(byte[] b) { var a = new int[b.Length / 4]; Buffer.BlockCopy(b, 0, a, 0, b.Length); return a; }
        static ushort[] Shorts(byte[] b) { var a = new ushort[b.Length / 2]; Buffer.BlockCopy(b, 0, a, 0, b.Length); return a; }
    }
}
