using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// One sheet of the yard's snow as this screen draws it (R1159 ②, YardSnowField): whoever walks over it (YardSnow.Steps.cs) and
    /// every big ball rolled over it (YardSnow.BigLook.cs) leaves a track, and the snow that goes on falling fills it again. Only
    /// drawn, each screen by itself: what can be packed and how the pawns run is the same with and without a track.
    ///   Snow that is pressed down is bluer, the more so the deeper (R1159 ③): the yard's sun is so strong that a lane rolled through
    ///   white snow does not show by its slopes alone.
    ///   The snow falls into the tracks a few rows at a time, and only the points that have changed are worked out again and sent on:
    ///   a yard trodden all over costs hardly more than one with a few steps in it.
    /// </summary>
    sealed class YardSnowSheet
    {
        /// <summary>How long the deepest track is there (s), what stays of the snow in it (a share of it), how often the drawn sheet is
        /// put right at most, and in what time the falling snow has gone over all of it once (s).</summary>
        internal const float FillsIn = 80f;
        const float Trodden = 0.2f, Every = 0.05f, Round = 1.5f;
        /// <summary>How many times as deep as it is a track is lit, over YardSnowField.Relief: it has to show from where the player
        /// looks.</summary>
        const float Deeper = 2.4f;
        /// <summary>How blue pressed snow gets (YardSnowField.Tones), and between which shares of it pressed down: one foot's soft dent
        /// stays nearly white, a print of its own lies in it (YardSnowPrints).</summary>
        const float Blue = 0.6f, BlueFrom = 0.4f, BlueAt = 0.78f;
        const MeshUpdateFlags Quietly = MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;

        [StructLayout(LayoutKind.Sequential)]
        struct Point { public Vector3 at, normal; public Vector2 look; }

        public readonly Mesh Mesh;
        readonly Vector2 from;
        readonly float cell;
        readonly int across, along;
        readonly float[] lies, low, own;         // the untouched snow's top; how far it is pressed down there; how blue it is by itself
        readonly float highest;                  // its highest top
        readonly int[] number;                   // a corner's number among the drawn points, row by row, and one more (0: not drawn)
        readonly Point[] points;
        readonly int[] pressed;                  // how many corners of each row are pressed down,
        readonly float[] filled;                 // and when the snow fell into that row last
        readonly bool[] marked;
        readonly List<int> changed = new List<int>();   // the corners to be put right: pressed or filled, and those beside them
        int row;                                 // where the snow falls next
        float next;

        /// <summary>How many of its corners are pressed down now (for the check).</summary>
        public int Tracks { get; private set; }

        /// <param name="from">Its first corner on the map (x, z).</param>
        /// <param name="lies">The snow's top at every corner of its cells, row by row (m; 0 and less: none there).</param>
        public YardSnowSheet(string title, Vector2 from, float cell, int across, int along, float[] lies)
        {
            this.from = from;
            this.cell = cell;
            this.across = across;
            this.along = along;
            this.lies = lies;
            int wide = across + 1, count = 0;
            low = new float[lies.Length];
            own = new float[lies.Length];
            marked = new bool[lies.Length];
            number = new int[lies.Length];
            pressed = new int[along + 1];
            filled = new float[along + 1];
            // Drawn is every cell that is not all under the floor.
            var cells = new List<int>();
            for (int j = 0; j < along; j++)
                for (int i = 0; i < across; i++)
                {
                    int k = j * wide + i;
                    if (Mathf.Max(Mathf.Max(lies[k], lies[k + 1]), Mathf.Max(lies[k + wide], lies[k + wide + 1])) <= 0f) continue;
                    cells.Add(k);
                    number[k] = number[k + 1] = number[k + wide] = number[k + wide + 1] = 1;
                }
            for (int k = 0; k < number.Length; k++) if (number[k] > 0) number[k] = ++count;
            points = new Point[count];
            for (int k = 0; k < lies.Length; k++)
            {
                highest = Mathf.Max(highest, lies[k]);
                if (number[k] == 0) continue;
                float x = from.x + k % wide * cell, z = from.y + k / wide * cell;
                own[k] = YardSnowField.Cloud(x, z);
                points[number[k] - 1] = new Point { at = new Vector3(x, 0f, z), look = new Vector2(0f, YardSnowField.Ripple(x, z)) };
            }
            for (int k = 0; k < lies.Length; k++) if (number[k] > 0) Place(k);
            var corners = new int[cells.Count * 6];
            int c = 0;
            foreach (int k in cells)
            {
                int near = number[k] - 1, right = number[k + 1] - 1, far = number[k + wide] - 1, both = number[k + wide + 1] - 1;
                corners[c++] = near; corners[c++] = far; corners[c++] = both;
                corners[c++] = near; corners[c++] = both; corners[c++] = right;
            }
            Mesh = new Mesh { name = title, indexFormat = count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            Mesh.MarkDynamic();
            Mesh.SetVertexBufferParams(count, new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.Normal),
                                       new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2));
            Mesh.SetVertexBufferData(points, 0, 0, count);
            Mesh.SetTriangles(corners, 0);
            Mesh.RecalculateBounds();
        }

        /// <summary>The snow's top at a corner now.</summary>
        float Top(int k) => lies[k] - low[k];

        // Which three corners a point lies between - on the one or the other of its cell's two triangles - and how far it is from
        // the first to the second, and on to the third.
        bool Within(float x, float z, out int a, out int b, out int c, out float toB, out float toC)
        {
            float u = (x - from.x) / cell, v = (z - from.y) / cell;
            int i = Mathf.FloorToInt(u), j = Mathf.FloorToInt(v);
            a = b = c = 0;
            toB = toC = 0f;
            if (i < 0 || j < 0 || i >= across || j >= along) return false;
            u -= i;
            v -= j;
            a = j * (across + 1) + i;
            b = v >= u ? a + across + 1 : a + 1;
            c = a + across + 2;
            toB = Mathf.Max(u, v);
            toC = Mathf.Min(u, v);
            return true;
        }

        /// <summary>How high its top is over the floor at a point of the map now, tracks and all, as it is drawn (0: none lies
        /// there).</summary>
        public float At(float x, float z)
        {
            if (!Within(x, z, out int a, out int b, out int c, out float toB, out float toC)) return 0f;
            float first = Top(a), second = Top(b);
            return Mathf.Max(0f, first + (second - first) * toB + (Top(c) - second) * toC);
        }

        /// <summary>And which way it faces there, as it is lit, and how blue it is (YardSnowField.Tones).</summary>
        public void Look(float x, float z, out Vector3 faces, out float tone)
        {
            faces = Vector3.up;
            tone = 0f;
            if (!Within(x, z, out int a, out int b, out int c, out float toB, out float toC)) return;
            Vector3 first = Lit(a), second = Lit(b);
            faces = (first + (second - first) * toB + (Lit(c) - second) * toC).normalized;
            tone = Tone(a) + (Tone(b) - Tone(a)) * toB + (Tone(c) - Tone(b)) * toC;
        }

        Vector3 Lit(int k) => number[k] > 0 ? points[number[k] - 1].normal : Vector3.up;

        /// <summary>How much of the snow that would lie at a point is still there, not trodden down (0 .. 1).</summary>
        public float Fresh(float x, float z)
        {
            int i = Mathf.RoundToInt((x - from.x) / cell), j = Mathf.RoundToInt((z - from.y) / cell);
            if (i < 0 || j < 0 || i > across || j > along) return 0f;
            int k = j * (across + 1) + i;
            return lies[k] > 0f ? Mathf.Clamp01(1f - low[k] / lies[k]) : 0f;
        }

        /// <summary>Something round of this radius, its middle here, rests on the snow or in it.</summary>
        public void Press(Vector3 at, float radius)
        {
            // As far out as it reaches down to the snow at all (a great ball is ten times as wide as what it rests on).
            float over = Mathf.Max(0f, at.y - highest), reach = radius * radius - over * over;
            if (reach <= 0f) return;
            reach = Mathf.Sqrt(reach);
            int left = Mathf.Max(0, Mathf.CeilToInt((at.x - reach - from.x) / cell)), right = Mathf.Min(across, Mathf.FloorToInt((at.x + reach - from.x) / cell));
            int near = Mathf.Max(0, Mathf.CeilToInt((at.z - reach - from.y) / cell)), far = Mathf.Min(along, Mathf.FloorToInt((at.z + reach - from.y) / cell));
            for (int j = near; j <= far; j++)
                for (int i = left; i <= right; i++)
                {
                    int k = j * (across + 1) + i;
                    if (number[k] == 0 || lies[k] <= 0f) continue;
                    float x = from.x + i * cell - at.x, z = from.y + j * cell - at.z, under = radius * radius - x * x - z * z;
                    if (under <= 0f) continue;
                    Lower(k, Mathf.Max(lies[k] * Trodden, at.y - Mathf.Sqrt(under)));
                }
        }

        /// <summary>A foot comes down here: the snow is trodden in round it, right under it to this share of what lay there.</summary>
        public void Tread(Vector3 at, float reach, float leaves)
        {
            int left = Mathf.Max(0, Mathf.CeilToInt((at.x - reach - from.x) / cell)), right = Mathf.Min(across, Mathf.FloorToInt((at.x + reach - from.x) / cell));
            int near = Mathf.Max(0, Mathf.CeilToInt((at.z - reach - from.y) / cell)), far = Mathf.Min(along, Mathf.FloorToInt((at.z + reach - from.y) / cell));
            for (int j = near; j <= far; j++)
                for (int i = left; i <= right; i++)
                {
                    int k = j * (across + 1) + i;
                    if (number[k] == 0 || lies[k] <= 0f) continue;
                    float x = from.x + i * cell - at.x, z = from.y + j * cell - at.z, off = Mathf.Sqrt(x * x + z * z) / reach;
                    if (off < 1f) Lower(k, lies[k] * Mathf.Lerp(leaves, 1f, off * off * (3f - 2f * off)));
                }
        }

        void Lower(int k, float top)
        {
            if (top >= Top(k) - 0.002f) return;
            if (low[k] <= 0f) { pressed[k / (across + 1)]++; Tracks++; }
            low[k] = lies[k] - top;
            Mark(k);
        }

        /// <summary>As if nobody had been in it.</summary>
        public void Clear()
        {
            for (int k = 0; k < low.Length; k++)
            {
                if (low[k] <= 0f) continue;
                low[k] = 0f;
                Mark(k);
            }
            Array.Clear(pressed, 0, pressed.Length);
            Tracks = 0;
            PutRight();
        }

        /// <summary>Every frame: the snow falls into the tracks, and the drawn sheet follows, not more often than it has to.</summary>
        public void Step(float now)
        {
            if (now < next || (Tracks == 0 && changed.Count == 0)) return;
            next = now + Every;
            PutRight();   // where somebody has just been
            if (Tracks == 0) return;
            for (int n = Mathf.CeilToInt((along + 1) * Every / Round); n > 0; n--)
            {
                if (pressed[row] > 0) Fill(row, Mathf.Min(now - filled[row], 2f * Round) / FillsIn);
                filled[row] = now;
                row = row < along ? row + 1 : 0;
            }
            PutRight();
        }

        // So much of the snow that lay there comes down on one row.
        void Fill(int j, float comes)
        {
            for (int k = j * (across + 1), end = k + across; k <= end; k++)
            {
                if (low[k] <= 0f) continue;
                low[k] -= lies[k] * comes;
                if (low[k] <= 0f) { low[k] = 0f; pressed[j]--; Tracks--; }
                Mark(k);
            }
        }

        // It is no longer as it is drawn; and the four beside it are lit by how it lies.
        void Mark(int k)
        {
            int i = k % (across + 1), j = k / (across + 1);
            One(k);
            if (i > 0) One(k - 1);
            if (i < across) One(k + 1);
            if (j > 0) One(k - across - 1);
            if (j < along) One(k + across + 1);
        }

        void One(int k)
        {
            if (marked[k] || number[k] == 0) return;
            marked[k] = true;
            changed.Add(k);
        }

        void PutRight()
        {
            if (changed.Count == 0) return;
            int first = int.MaxValue, last = 0;
            foreach (int k in changed)
            {
                marked[k] = false;
                Place(k);
                first = Mathf.Min(first, number[k] - 1);
                last = Mathf.Max(last, number[k] - 1);
            }
            changed.Clear();
            Mesh.SetVertexBufferData(points, first, first, last - first + 1, 0, Quietly);
        }

        // A drawn point as its corner lies now.
        void Place(int k)
        {
            int i = k % (across + 1), j = k / (across + 1);
            float west = Shown(i > 0 ? k - 1 : k), east = Shown(i < across ? k + 1 : k);
            float south = Shown(j > 0 ? k - across - 1 : k), north = Shown(j < along ? k + across + 1 : k);
            ref var p = ref points[number[k] - 1];
            p.at.y = Top(k);
            p.normal = new Vector3((west - east) * YardSnowField.Relief, 2f * cell, (south - north) * YardSnowField.Relief).normalized;
            p.look.x = YardSnowField.OnTones(Tone(k));
        }

        // The top as it is lit.
        float Shown(int k) => lies[k] - Deeper * low[k];

        float Tone(int k)
        {
            if (low[k] <= 0f) return own[k];
            float much = Mathf.Clamp01((low[k] / lies[k] - BlueFrom) / (BlueAt - BlueFrom));
            return Mathf.Lerp(own[k], Blue, much * much * (3f - 2f * much));
        }
    }
}
