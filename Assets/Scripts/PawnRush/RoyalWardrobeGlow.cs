using System;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush
{
    // The light the royal wardrobe itself gives back (R1154): for every metre of the room how much light its walls, floor and vault
    // send there after the lamps have shone on them, from where most of it comes, and how much of the chandeliers can be seen from
    // there. Reckoned outside Unity in a minute (ArtSource/PawnRush/RoyalWardrobe/join/bounce.py) and kept in Resources/RoyalWardrobe/
    // glow.bytes, about 3 MB for the whole map; no picture on any model, no lightmap. RoyalWardrobeLit.shader reads it for the room,
    // At() for whoever walks through it (the scene's ambient light, RoyalWardrobeLighting). Beside it lies contact.png (contact.py): the
    // shade the standing things throw on the two walked floors, seen from above; and near.bytes (corners.py): for every quarter of a metre how
    // far away the nearest surface is. The shader looks from each point a little out into the room and upward in it: corners, shelves, folds and
    // what lies under a gallery are darker, though hardly any of the room's three hundred lamps casts a shadow.
    //
    // The file: "RWG1", the cells along x, y, z and the kinds of lamps (4 ints: 1, all lamps together, or every layer of lamps.txt by
    // itself for trying them out), a cell's size and the first one's corner in the section's frame (4 floats); what is seen of the
    // chandeliers (a byte a cell, x running first, then y, then z); and for each kind the light (3 halves a cell) and its way (3 signed
    // bytes a cell, 127: all of it comes from there).
    // near.bytes: "RWN1", its cells along x, y, z (3 ints), a cell's size, the first one's corner and how far away 255 is (5 floats), and
    // deflated a byte a cell.
    public sealed class RoyalWardrobeGlow
    {
        const string File = "RoyalWardrobe/glow", Contact = "RoyalWardrobe/contact", Near = "RoyalWardrobe/near";
        static readonly int GlowId = Shader.PropertyToID("_RwGlow"), WayId = Shader.PropertyToID("_RwWay"), CornerId = Shader.PropertyToID("_RwCorner"),
                            SizeId = Shader.PropertyToID("_RwSize"), ContactId = Shader.PropertyToID("_RwContact"), NearId = Shader.PropertyToID("_RwNear"),
                            NearCornerId = Shader.PropertyToID("_RwNearCorner"), NearSizeId = Shader.PropertyToID("_RwNearSize");

        /// <summary>How far before a surface its light is read (cells): not inside the wall it belongs to.</summary>
        const float Before = .7f;

        /// <summary>The hall's middle: what is as bright as it is no nook.</summary>
        static readonly Vector3 Middle = new Vector3(0f, 14f, 60f);

        /// <summary>For the picture tool only: set, every Mix keeps these nooks (Nooks of the whole light). Without that a single kind of lamp's picture
        /// would show more in its mirrors than the same lamp adds to all the others.</summary>
        public static byte[] Kept;

        public readonly int X, Y, Z, Kinds;
        public readonly float Cell;
        public readonly Vector3 Corner;
        readonly byte[] open;
        readonly ushort[][] lights;
        readonly sbyte[][] ways;
        readonly Vector3[] glow, way;     // the kinds together, as Mix weighed them
        readonly Texture2D contact;
        Texture3D glowPicture, wayPicture, nearPicture;
        Vector4 nearCorner, nearSize;

        /// <summary>How little of a nook every cell is (255: none), as the last Mix found it.</summary>
        public byte[] Nooks { get; private set; }

        public static RoyalWardrobeGlow Load()
        {
            var file = Resources.Load<TextAsset>(File);
            if (file == null) return null;
            var glow = new RoyalWardrobeGlow(file.bytes);
            Resources.UnloadAsset(file);
            return glow;
        }

        RoyalWardrobeGlow(byte[] b)
        {
            if (b.Length < 36 || b[0] != 'R' || b[1] != 'W' || b[2] != 'G' || b[3] != '1') throw new FormatException(File);
            X = BitConverter.ToInt32(b, 4);
            Y = BitConverter.ToInt32(b, 8);
            Z = BitConverter.ToInt32(b, 12);
            Kinds = BitConverter.ToInt32(b, 16);
            Cell = BitConverter.ToSingle(b, 20);
            Corner = new Vector3(BitConverter.ToSingle(b, 24), BitConverter.ToSingle(b, 28), BitConverter.ToSingle(b, 32));
            int n = X * Y * Z, at = 36;
            open = new byte[n];
            Buffer.BlockCopy(b, at, open, 0, n);
            at += n;
            lights = new ushort[Kinds][];
            ways = new sbyte[Kinds][];
            for (int k = 0; k < Kinds; k++)
            {
                Buffer.BlockCopy(b, at, lights[k] = new ushort[n * 3], 0, n * 6);
                Buffer.BlockCopy(b, at + n * 6, ways[k] = new sbyte[n * 3], 0, n * 3);
                at += n * 9;
            }
            glow = new Vector3[n];
            way = new Vector3[n];
            contact = Resources.Load<Texture2D>(Contact);
            var near = Resources.Load<TextAsset>(Near);
            if (near == null) return;
            ReadNear(near.bytes);
            Resources.UnloadAsset(near);
        }

        void ReadNear(byte[] b)
        {
            if (b.Length < 36 || b[0] != 'R' || b[1] != 'W' || b[2] != 'N' || b[3] != '1') throw new FormatException(Near);
            int x = BitConverter.ToInt32(b, 4), y = BitConverter.ToInt32(b, 8), z = BitConverter.ToInt32(b, 12), at = 0;
            float cell = BitConverter.ToSingle(b, 16);
            nearCorner = new Vector4(BitConverter.ToSingle(b, 20), BitConverter.ToSingle(b, 24), BitConverter.ToSingle(b, 28), BitConverter.ToSingle(b, 32));
            nearSize = new Vector4(x * cell, y * cell, z * cell, 0f);
            var cells = new byte[x * y * z];
            using (var packed = new DeflateStream(new MemoryStream(b, 36, b.Length - 36), CompressionMode.Decompress))
                for (int n; at < cells.Length && (n = packed.Read(cells, at, cells.Length - at)) > 0;) at += n;
            if (at != cells.Length) throw new FormatException(Near);
            nearPicture = new Texture3D(x, y, z, GraphicsFormat.R8_UNorm, TextureCreationFlags.None)
                { name = "Royal wardrobe near things", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
            nearPicture.SetPixelData(cells, 0);
            nearPicture.Apply(false, true);
        }

        static float Brightness(Vector3 c) => .2126f * c.x + .7152f * c.y + .0722f * c.z;

        /// <summary>The kinds of lamps weighed (1: as strong as they were reckoned with), a rest of light added that comes from everywhere (less of it
        /// where little is seen of the chandeliers), and made into the two pictures the room's shader reads. colour: how much of its colour the light keeps
        /// (0: grey) that warm lamps have sent from wood and velvet to the next wall.</summary>
        public void Mix(Vector3 rest, float colour, params float[] share)
        {
            int n = X * Y * Z;
            Array.Clear(glow, 0, n);
            Array.Clear(way, 0, n);
            for (int k = 0; k < Kinds; k++)
            {
                float s = k < share.Length ? share[k] : 1f;
                if (s <= 0f) continue;
                var light = lights[k];
                var from = ways[k];
                for (int i = 0, j = 0; i < n; i++, j += 3)
                {
                    var c = new Vector3(Mathf.HalfToFloat(light[j]), Mathf.HalfToFloat(light[j + 1]), Mathf.HalfToFloat(light[j + 2])) * s;
                    glow[i] += c;
                    way[i] += new Vector3(from[j], from[j + 1], from[j + 2]) * (Brightness(c) / 127f);
                }
            }
            var first = new ushort[n * 4];
            var second = new Color32[n];
            for (int i = 0; i < n; i++)
            {
                glow[i] = Vector3.LerpUnclamped(Vector3.one * Brightness(glow[i]), glow[i], colour) + rest * (.4f + .6f / 255f * open[i]);
                way[i] /= Mathf.Max(Brightness(glow[i]), 1e-6f);
            }
            float middle = Mathf.Max(BrightnessAt(Middle), 1e-4f);
            Nooks = Kept;
            if (Nooks == null || Nooks.Length != n)
            {
                Nooks = new byte[n];
                for (int i = 0; i < n; i++) Nooks[i] = (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(Brightness(glow[i]) / middle));
            }
            for (int i = 0, j = 0; i < n; i++, j += 4)
            {
                first[j] = Mathf.FloatToHalf(glow[i].x);
                first[j + 1] = Mathf.FloatToHalf(glow[i].y);
                first[j + 2] = Mathf.FloatToHalf(glow[i].z);
                first[j + 3] = Mathf.FloatToHalf(open[i] / 255f);
                second[i] = new Color(way[i].x * .5f + .5f, way[i].y * .5f + .5f, way[i].z * .5f + .5f, Nooks[i] / 255f);
            }
            if (glowPicture == null)
            {
                glowPicture = Picture("Royal wardrobe glow", GraphicsFormat.R16G16B16A16_SFloat);
                wayPicture = Picture("Royal wardrobe way of the light", GraphicsFormat.R8G8B8A8_UNorm);
            }
            glowPicture.SetPixelData(first, 0);
            glowPicture.Apply(false, false);
            wayPicture.SetPixelData(second, 0);
            wayPicture.Apply(false, false);
        }

        Texture3D Picture(string name, GraphicsFormat format) =>
            new Texture3D(X, Y, Z, format, TextureCreationFlags.None) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };

        /// <summary>Hands the pictures to the room's shader.</summary>
        public void Show()
        {
            Shader.SetGlobalTexture(GlowId, glowPicture);
            Shader.SetGlobalTexture(WayId, wayPicture);
            Shader.SetGlobalVector(CornerId, new Vector4(Corner.x, Corner.y, Corner.z, Before * Cell));
            Shader.SetGlobalVector(SizeId, new Vector4(X * Cell, Y * Cell, Z * Cell, contact != null ? 1f : 0f));
            if (contact != null) Shader.SetGlobalTexture(ContactId, contact);
            Shader.SetGlobalVector(NearCornerId, nearPicture != null ? nearCorner : Vector4.zero);
            if (nearPicture == null) return;
            Shader.SetGlobalVector(NearSizeId, nearSize);
            Shader.SetGlobalTexture(NearId, nearPicture);
        }

        /// <summary>The light at a place of the section's frame: what comes from all round on the average, and the way most of it comes from (its
        /// length: how much of it).</summary>
        public void At(Vector3 local, out Vector3 light, out Vector3 from)
        {
            var p = (local - Corner) / Cell - Vector3.one * .5f;
            p = new Vector3(Mathf.Clamp(p.x, 0f, X - 1.001f), Mathf.Clamp(p.y, 0f, Y - 1.001f), Mathf.Clamp(p.z, 0f, Z - 1.001f));
            int x = (int)p.x, y = (int)p.y, z = (int)p.z;
            float fx = p.x - x, fy = p.y - y, fz = p.z - z;
            light = from = Vector3.zero;
            for (int k = 0; k < 8; k++)
            {
                int a = k & 1, b = (k >> 1) & 1, c = k >> 2, i = ((z + c) * Y + y + b) * X + x + a;
                float share = (a == 1 ? fx : 1f - fx) * (b == 1 ? fy : 1f - fy) * (c == 1 ? fz : 1f - fz);
                light += glow[i] * share;
                from += way[i] * share;
            }
        }

        /// <summary>The same as the scene's ambient light takes it (world: the way turned with the section).</summary>
        public SphericalHarmonicsL2 Ambient(Vector3 local, Quaternion turn, float strength)
        {
            At(local, out var light, out var from);
            light *= strength;
            var way = turn * from * 2f;
            var sh = new SphericalHarmonicsL2();
            for (int c = 0; c < 3; c++)
            {
                sh[c, 0] = light[c];
                sh[c, 1] = light[c] * way.y;
                sh[c, 2] = light[c] * way.z;
                sh[c, 3] = light[c] * way.x;
            }
            return sh;
        }

        public float BrightnessAt(Vector3 local)
        {
            At(local, out var light, out _);
            return Brightness(light);
        }

        public void Free()
        {
            if (glowPicture != null) UnityEngine.Object.Destroy(glowPicture);
            if (wayPicture != null) UnityEngine.Object.Destroy(wayPicture);
            if (nearPicture != null) UnityEngine.Object.Destroy(nearPicture);
            glowPicture = wayPicture = nearPicture = null;
        }
    }
}
