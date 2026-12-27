// JY's look (2026-12-27): what stands in the hall as half metre cubes of light (.cffield, made by look3/field.py), brought in as a
// packed 3D picture with its smaller sizes. The floor's mirror (Look3Mirror.shader) looks here for what the frame does not show.
using System;
using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace ChessFight.PawnRush.Editor
{
    [ScriptedImporter(1, "cffield")]
    public sealed class HallFieldImporter : ScriptedImporter
    {
        const int Head = 28;

        public override void OnImportAsset(AssetImportContext ctx)
        {
            byte[] file = File.ReadAllBytes(ctx.assetPath);
            int x = BitConverter.ToInt32(file, 0), y = BitConverter.ToInt32(file, 4), z = BitConverter.ToInt32(file, 8);
            const int Sizes = 5;
            var volume = new Texture3D(x, y, z, TextureFormat.BC7, Sizes) { name = Path.GetFileNameWithoutExtension(ctx.assetPath), wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            var now = new byte[x * y * z * 4];
            Buffer.BlockCopy(file, Head, now, 0, now.Length);
            for (int size = 0; size < Sizes; size++)
            {
                volume.SetPixelData(Pack(now, x, y, z), size);
                if (size + 1 < Sizes) now = Half(now, ref x, ref y, ref z);
            }
            volume.Apply(false, true);
            ctx.AddObjectToAsset("field", volume);
            ctx.SetMainObject(volume);
        }

        public static (Vector4 low, Vector4 size) Place(string path)
        {
            byte[] head = new byte[Head];
            using (var f = File.OpenRead(path)) f.Read(head, 0, Head);
            return (new Vector4(BitConverter.ToSingle(head, 12), BitConverter.ToSingle(head, 16), BitConverter.ToSingle(head, 20), BitConverter.ToSingle(head, 24)), new Vector4(BitConverter.ToInt32(head, 0), BitConverter.ToInt32(head, 4), BitConverter.ToInt32(head, 8), 0));
        }

        // Each layer packed on its own, one after the other, as the 3D picture keeps them. A side is filled up to whole blocks of four.
        static byte[] Pack(byte[] a, int x, int y, int z)
        {
            int w = (x + 3) / 4 * 4, h = (y + 3) / 4 * 4, layer = w * h;
            var all = new byte[layer * z];
            var flat = new Color32[w * h];
            for (int k = 0; k < z; k++)
            {
                for (int j = 0; j < h; j++) for (int i = 0; i < w; i++)
                {
                    int at = (Mathf.Min(i, x - 1) + x * (Mathf.Min(j, y - 1) + y * k)) * 4;
                    flat[i + w * j] = new Color32(a[at], a[at + 1], a[at + 2], a[at + 3]);
                }
                var t = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
                t.SetPixels32(flat);
                EditorUtility.CompressTexture(t, TextureFormat.BC7, TextureCompressionQuality.Normal);
                Buffer.BlockCopy(t.GetRawTextureData(), 0, all, k * layer, layer);
                DestroyImmediate(t);
            }
            return all;
        }

        // The next smaller size: light weighed by how much of each cube is covered.
        static byte[] Half(byte[] a, ref int x, ref int y, ref int z)
        {
            int u = Mathf.Max(1, x / 2), v = Mathf.Max(1, y / 2), w = Mathf.Max(1, z / 2), x0 = x, y0 = y, z0 = z;
            var b = new byte[u * v * w * 4];
            System.Threading.Tasks.Parallel.For(0, w, k =>
            {
                for (int j = 0; j < v; j++) for (int i = 0; i < u; i++)
                {
                    float r = 0, g = 0, l = 0, cover = 0, weight = 0;
                    for (int c = 0; c < 8; c++)
                    {
                        int at = (Math.Min(i * 2 + (c & 1), x0 - 1) + x0 * (Math.Min(j * 2 + (c >> 1 & 1), y0 - 1) + y0 * Math.Min(k * 2 + (c >> 2), z0 - 1))) * 4;
                        float q = a[at + 3] + .5f;
                        r += a[at] * q; g += a[at + 1] * q; l += a[at + 2] * q; weight += q; cover += a[at + 3];
                    }
                    int to = (i + u * (j + v * k)) * 4;
                    b[to] = (byte)(r / weight + .5f); b[to + 1] = (byte)(g / weight + .5f); b[to + 2] = (byte)(l / weight + .5f);
                    b[to + 3] = (byte)Math.Min(255f, cover / 8f * 1.6f + .5f);                    // a wall is thinner than the cube it is in
                }
            });
            x = u; y = v; z = w;
            return b;
        }
    }
}
