// JY's look (2026-12-27): reads a hall picture (.cfhall), one merged still model with its light at the corners, written by
// ArtSource/PawnRush/GrandStairHall/look3/e_pack.py. The repository keeps the small file; Unity keeps the meshes it makes from it.
// The reception's still parts (R1203) come the same way (regalia/bake.py). What they stand in for in the hall itself is set apart here
// (StoodIn), so that the game can show the hall with them or as it came (GrandStairHallPicture.Reception).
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
    [ScriptedImporter(7, "cfhall")]
    public sealed class HallPictureImporter : ScriptedImporter
    {
        /// <summary>The reception's own materials are named so; what has none there wears the hall's.</summary>
        public const string ReceptionOwn = "Hall3_Reception";

        [Serializable] class Part { public string mat; public int start, count; }
        [Serializable] class Cell { public string name; public int verts, tris; public Part[] subs; public float[] origin, min, max; public float step; public int[] pos, nor, col, uv, luv, light, index; public object Copy() => MemberwiseClone(); }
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
            var cells = new List<(Cell cell, string name, int[] index)>();
            foreach (var cell in head.chunks)
            {
                int[] index = Ints(Read(file, start, cell.index));
                for (int i = 1; i < index.Length; i++) index[i] += index[i - 1];
                if (root.name != GrandStairHallPicture.HallName) { cells.Add((cell, cell.name, index)); continue; }
                var (rest, own) = Apart(cell, file, start, index);
                if (rest != null) cells.Add((cell, cell.name, rest));
                if (own != null) cells.Add((own.Value.cell, GrandStairHallPicture.PlainName + " " + cell.name, own.Value.index));
            }
            foreach (var (cell, name, index) in cells)
            {
                var mesh = Build(cell, name, file, start, index);
                ctx.AddObjectToAsset(name, mesh);
                var part = new GameObject(name);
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
                    string at = folder + "/" + names[k].Replace("M3_", "Hall3_") + ".mat", own = folder + "/" + names[k].Replace("M3_", ReceptionOwn) + ".mat";
                    if (root.name != GrandStairHallPicture.HallName && File.Exists(own)) at = own;      // the reception is made finer: its marble, its flowers
                    if (!materials.TryGetValue(at, out var m))
                    {
                        m = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(at);
                        if (m == null) ctx.DependsOnSourceAsset(at);          // read again once it is there
                        materials[at] = m;
                    }
                    set[k] = m;
                }
                renderer.sharedMaterials = set;
                Mirror(ctx, cell, name, file, start, index, root.transform, folder);
            }
            ctx.AddObjectToAsset("hall", root);
            ctx.SetMainObject(root);
        }

        // What the reception stands in for (R1203): the landing's plain wall and podium, for its balustrade and flower bed; the bare face of the
        // dais's drum and the landing's bare side to the round hall with the foot of the curving stair, for their arches. The same rule as
        // stood_in in ArtSource/PawnRush/GrandStairHall/regalia/cfhall.py, which bakes the reception's light without them: keep them in step.
        static bool StoodIn(string mat, Vector3 low, Vector3 high, float nearHub, float farHub)
        {
            bool Inside(float x0, float x1, float y0, float y1, float z0, float z1) => low.x > x0 && high.x < x1 && low.y > y0 && high.y < y1 && low.z > z0 && high.z < z1;
            if (mat == "M3_Stone" || mat == "M3_Gold" || mat == "M3_GoldThin")
                return Inside(-6.9f, 8.9f, 7.98f, 10.6f, 56.8f, 57.9f)
                    || Inside(7.9f, 14.15f, 7.98f, 9.8f, 51.1f, 57.9f) && (high.x > 8.62f || high.z > 51.95f)          // the grand stair's newel in the podium's corner stays
                    || Inside(-14.2f, 14.2f, 7.4f, 8f, 65.98f, 66.2f) || Inside(3.8f, 12.7f, 7.5f, 7.9f, 65.7f, 68.56f);   // the band under the edge of the landing's north side and of the stair's foot
            if (mat == "M3_StepMarble") return Inside(3.95f, 4.05f, -5.1f, 8.05f, 63.4f, 68.45f) || Inside(3.95f, 15.6f, -5.1f, 8.05f, 68.35f, 68.43f);
            return mat == "M3_Under" && (nearHub > 7.94f && farHub < 8.06f && high.y - low.y > .05f && low.y > -5.1f && high.y < 16f || Inside(-14.1f, 14.1f, -5.1f, 8.05f, 65.95f, 66.05f));
        }

        // A cell in two: what stays whatever the hall wears, and what gives way to the reception. Either is null where there is none.
        static (int[] rest, (Cell cell, int[] index)? own) Apart(Cell c, byte[] file, int start, int[] index)
        {
            int[] pos = Ints(Read(file, start, c.pos));
            Vector3 At(int v) => new Vector3(c.origin[0] + pos[v * 3] * c.step, c.origin[1] + pos[v * 3 + 1] * c.step, c.origin[2] + pos[v * 3 + 2] * c.step);
            float FromHub(Vector3 p) => new Vector2(p.x, p.z - 92f).magnitude;
            List<int> rest = new List<int>(index.Length), own = new List<int>();
            List<Part> restParts = new List<Part>(), ownParts = new List<Part>();
            Vector3 lowest = Vector3.one * float.MaxValue, highest = Vector3.one * float.MinValue;
            foreach (var s in c.subs)
            {
                int restFrom = rest.Count, ownFrom = own.Count;
                bool may = s.mat == "M3_Stone" || s.mat == "M3_Gold" || s.mat == "M3_GoldThin" || s.mat == "M3_Under" || s.mat == "M3_StepMarble";
                for (int i = s.start; i < s.start + s.count; i += 3)
                {
                    bool gives = false;
                    if (may)
                    {
                        Vector3 p = At(index[i]), q = At(index[i + 1]), r = At(index[i + 2]), low = Vector3.Min(p, Vector3.Min(q, r)), high = Vector3.Max(p, Vector3.Max(q, r));
                        float a = FromHub(p), b = FromHub(q), d = FromHub(r);
                        gives = StoodIn(s.mat, low, high, Mathf.Min(a, Mathf.Min(b, d)), Mathf.Max(a, Mathf.Max(b, d)));
                        if (gives) { lowest = Vector3.Min(lowest, low); highest = Vector3.Max(highest, high); }
                    }
                    var to = gives ? own : rest;
                    to.Add(index[i]); to.Add(index[i + 1]); to.Add(index[i + 2]);
                }
                if (rest.Count > restFrom) restParts.Add(new Part { mat = s.mat, start = restFrom, count = rest.Count - restFrom });
                if (own.Count > ownFrom) ownParts.Add(new Part { mat = s.mat, start = ownFrom, count = own.Count - ownFrom });
            }
            if (own.Count == 0) return (index, null);
            var apart = (Cell)c.Copy();
            apart.subs = ownParts.ToArray();
            apart.min = new[] { lowest.x, lowest.y, lowest.z };
            apart.max = new[] { highest.x, highest.y, highest.z };
            c.subs = restParts.ToArray();
            return (rest.Count > 0 ? rest.ToArray() : null, (apart, own.ToArray()));
        }

        // The polished floors once more, on their own, for the pass that adds what they mirror.
        static void Mirror(AssetImportContext ctx, Cell c, string name, byte[] file, int start, int[] index, Transform root, string folder)
        {
            int count = 0;
            foreach (var p in c.subs) if (Polished(p.mat)) count += p.count;
            if (count == 0) return;
            int[] pos = Ints(Read(file, start, c.pos));
            ushort[] nor = Shorts(Read(file, start, c.nor)), joints = Shorts(Read(file, start, c.light));
            byte[] col = Read(file, start, c.col);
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
            var mesh = new Mesh { name = name + " mirror", indexFormat = IndexFormat.UInt32 };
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

        static Mesh Build(Cell c, string name, byte[] file, int start, int[] index)
        {
            int[] pos = Ints(Read(file, start, c.pos));
            ushort[] nor = Shorts(Read(file, start, c.nor)), uv = Shorts(Read(file, start, c.uv)), place = Shorts(Read(file, start, c.luv)), light = Shorts(Read(file, start, c.light));
            byte[] col = Read(file, start, c.col);
            // the corners these triangles have (a cell taken apart has others too)
            var slot = new int[c.verts];
            int used = 0;
            foreach (int i in index) if (slot[i] == 0) slot[i] = ++used;
            var corners = new Corner[used];
            for (int i = 0; i < c.verts; i++)
            {
                if (slot[i] == 0) continue;
                corners[slot[i] - 1] = new Corner
                {
                    At = new Vector3(c.origin[0] + pos[i * 3] * c.step, c.origin[1] + pos[i * 3 + 1] * c.step, c.origin[2] + pos[i * 3 + 2] * c.step),
                    Nx = (short)nor[i * 4], Ny = (short)nor[i * 4 + 1], Nz = (short)nor[i * 4 + 2], Piece = (short)nor[i * 4 + 3],
                    Open = col[i * 4], Worn = col[i * 4 + 1], Spare = col[i * 4 + 2], InPicture = col[i * 4 + 3],
                    U = uv[i * 2], V = uv[i * 2 + 1], PlaceU = place[i * 2], PlaceV = place[i * 2 + 1],
                    LightR = light[i * 4], LightG = light[i * 4 + 1], LightB = light[i * 4 + 2], Sun = light[i * 4 + 3],
                };
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertexBufferParams(used, Layout);
            mesh.SetVertexBufferData(corners, 0, 0, used);
            var parts = new List<(int start, int count)>();
            foreach (var s in c.subs) parts.Add((s.start, s.count));
            int whole = index.Length;
            foreach (var s in c.subs) if (Strips(s.mat)) { parts.Add((whole, s.count)); whole += s.count; }
            var all = new int[whole];
            for (int i = 0; i < index.Length; i++) all[i] = slot[index[i]] - 1;
            for (int k = c.subs.Length, n = 0; k < parts.Count; k++) { while (!Strips(c.subs[n].mat)) n++; Array.Copy(all, c.subs[n].start, all, parts[k].start, parts[k].count); n++; }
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
