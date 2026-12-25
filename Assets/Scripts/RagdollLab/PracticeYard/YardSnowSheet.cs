using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// One sheet of the yard's snow as this screen draws it (R1159 ②, YardSnowField): whoever walks over it (YardSnow.Steps.cs) and
    /// every big ball rolled over it (YardSnow.BigLook.cs) leaves a track, and the snow that goes on falling fills it again. Only
    /// drawn, each screen by itself: what can be packed and how the pawns run is the same with and without a track.
    /// </summary>
    sealed class YardSnowSheet
    {
        /// <summary>How long the deepest track is there (s), what stays of the snow in it (a share of it), and how often the drawn
        /// sheet is put right at most, and how often while only the snow falls (s).</summary>
        internal const float FillsIn = 80f;
        const float Trodden = 0.2f, Every = 0.05f, EveryFilling = 0.7f;
        /// <summary>How many times as deep as it is a track is lit, over YardSnowField.Relief: it has to show from where the player
        /// looks.</summary>
        const float Deeper = 2.4f;

        public readonly Mesh Mesh;
        readonly Vector2 from;
        readonly float cell;
        readonly int across, along;
        readonly float[] lies, low;              // the untouched snow's top; how far it is pressed down there
        readonly float highest;                  // its highest top
        readonly int[] number;                   // a corner's number among the drawn points, and one more (0: not drawn)
        readonly List<Vector3> points, normals;
        readonly List<int> tracks = new List<int>(), healed = new List<int>();
        readonly List<int> fresh = new List<int>();   // pressed since the sheet was last put right
        float next, filledAt;

        public YardSnowSheet(Mesh mesh, Vector2 from, float cell, int across, int along, float[] lies, int[] number, List<Vector3> points, List<Vector3> normals)
        {
            Mesh = mesh;
            this.from = from;
            this.cell = cell;
            this.across = across;
            this.along = along;
            this.lies = lies;
            this.number = number;
            this.points = points;
            this.normals = normals;
            low = new float[lies.Length];
            foreach (float top in lies) highest = Mathf.Max(highest, top);
        }

        /// <summary>How many of its corners are pressed down now (for the check).</summary>
        public int Tracks => tracks.Count;

        /// <summary>The snow's top at a corner now.</summary>
        float Top(int k) => lies[k] - low[k];

        /// <summary>How high its top is over the floor at a point of the map now, tracks and all, as it is drawn (0: none lies
        /// there).</summary>
        public float At(float x, float z)
        {
            float u = (x - from.x) / cell, v = (z - from.y) / cell;
            int i = Mathf.FloorToInt(u), j = Mathf.FloorToInt(v);
            if (i < 0 || j < 0 || i >= across || j >= along) return 0f;
            int k = j * (across + 1) + i;
            u -= i;
            v -= j;
            // On the one or the other of the cell's two triangles (YardSnowField.Sheet).
            float a = Top(k), c = Top(k + across + 2), other = v >= u ? Top(k + across + 1) : Top(k + 1);
            return Mathf.Max(0f, v >= u ? a + (other - a) * v + (c - other) * u : a + (other - a) * u + (c - other) * v);
        }

        /// <summary>Which way the snow faces there, as it is lit.</summary>
        public Vector3 Faces(float x, float z)
        {
            float u = (x - from.x) / cell, v = (z - from.y) / cell;
            int i = Mathf.FloorToInt(u), j = Mathf.FloorToInt(v);
            if (i < 0 || j < 0 || i >= across || j >= along) return Vector3.up;
            int k = j * (across + 1) + i;
            u -= i;
            v -= j;
            Vector3 a = Lit(k), c = Lit(k + across + 2), other = v >= u ? Lit(k + across + 1) : Lit(k + 1);
            return (v >= u ? a + (other - a) * v + (c - other) * u : a + (other - a) * u + (c - other) * v).normalized;
        }

        Vector3 Lit(int k) => number[k] > 0 ? normals[number[k] - 1] : Vector3.up;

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
            if (low[k] <= 0f) tracks.Add(k);
            low[k] = lies[k] - top;
            fresh.Add(k);
        }

        /// <summary>As if nobody had been in it.</summary>
        public void Clear()
        {
            foreach (int k in tracks) { low[k] = 0f; fresh.Add(k); }
            tracks.Clear();
            foreach (int k in fresh) Draw(k);
            foreach (int k in fresh) LightRound(k);
            fresh.Clear();
            Mesh.SetVertices(points);
            Mesh.SetNormals(normals);
        }

        /// <summary>Every frame: the snow falls into the tracks, and the drawn sheet follows, not more often than it has to.</summary>
        public void Step(float now)
        {
            if (tracks.Count == 0 || now < next) return;
            bool fills = now - filledAt >= EveryFilling;
            if (fresh.Count == 0 && !fills) return;
            next = now + Every;
            healed.Clear();
            if (fills)
            {
                float comes = Mathf.Min(now - filledAt, 2f) / FillsIn;
                filledAt = now;
                for (int n = tracks.Count - 1; n >= 0; n--)
                {
                    int k = tracks[n];
                    low[k] -= lies[k] * comes;
                    if (low[k] > 0f) continue;
                    low[k] = 0f;
                    healed.Add(k);
                    tracks[n] = tracks[tracks.Count - 1];
                    tracks.RemoveAt(tracks.Count - 1);
                }
            }
            // All of the tracks only as the snow falls into them; between that a few steps' worth (a yard trodden all over has
            // thousands of corners). The heights first: a corner's light comes from the four beside it.
            var changed = fills ? tracks : fresh;
            foreach (int k in changed) Draw(k);
            foreach (int k in healed) Draw(k);
            foreach (int k in changed) LightRound(k);
            foreach (int k in healed) LightRound(k);
            fresh.Clear();
            Mesh.SetVertices(points);
            Mesh.SetNormals(normals);
        }

        void LightRound(int k)
        {
            int i = k % (across + 1), j = k / (across + 1);
            Light(i, j);
            Light(i - 1, j);
            Light(i + 1, j);
            Light(i, j - 1);
            Light(i, j + 1);
        }

        void Draw(int k)
        {
            int n = number[k] - 1;
            if (n < 0) return;
            var p = points[n];
            p.y = Top(k);
            points[n] = p;
        }

        void Light(int i, int j)
        {
            if (i < 0 || j < 0 || i > across || j > along) return;
            int k = j * (across + 1) + i, n = number[k] - 1;
            if (n >= 0) normals[n] = Slope(i, j);
        }

        // The top as it is lit.
        float Shown(int k) => lies[k] - Deeper * low[k];

        Vector3 Slope(int i, int j)
        {
            int k = j * (across + 1) + i;
            float west = Shown(i > 0 ? k - 1 : k), east = Shown(i < across ? k + 1 : k);
            float south = Shown(j > 0 ? k - across - 1 : k), north = Shown(j < along ? k + across + 1 : k);
            return new Vector3((west - east) * YardSnowField.Relief, 2f * cell, (south - north) * YardSnowField.Relief).normalized;
        }
    }
}
