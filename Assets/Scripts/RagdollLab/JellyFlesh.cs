using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// A body as one lump of soft flesh, by physics alone (dy, 2026-12-31: "쉐이프키 애니메이션같은거 넣지마. 물리로만해"): a grid of
    /// points round the skin as it was modelled, filled with small pyramids that keep their volume and, weakly, their shape.
    /// Every small step the points fall, run into what stands there, and the pyramids pull at them (extended position based dynamics
    /// with a stable neo-Hookean solid, Macklin and Müller 2021). The skin hangs in the grid and goes where the grid goes.
    /// It knows no scene: who uses it says what it runs into (Floor, Post) and what pulls at it (Pull, Push).
    /// </summary>
    public sealed class JellyFlesh
    {
        // ---------------------------------------------------------------- what it is made of (all per kilogram: m²/s²)

        public float Shape = 14f;           // how hard it holds its shape: jelly some 10, rubber some 1000
        public float Limit = 0f;            // how much harder it gets the farther it is stretched or pressed flat: jelly gives way at once, but not far
        public float Volume = 420f;         // how hard it holds its volume
        public float Thick = 55f;           // 1/s: how fast parts that move against each other come to rest in it (its viscosity)
        public float Even = 0.35f;          // 0 to 1, each second step: how much it is kept from creasing (never from giving way as a whole)
        public Vector3 Fall = Vector3.down * 9.81f;
        public Vector3 Push;                // m/s²: on all of it

        // ---------------------------------------------------------------- the grid

        readonly int count;                 // points
        readonly float[] x, was, v, light;  // three each: where, where a step ago, how fast; one each: 1 / mass
        readonly int[] pyramid;             // four points each, five pyramids to a cube
        readonly int[] corner;              // and which of its cube's eight each of the four is
        readonly float[] rest, volume, share;           // nine each: the inverse of its three edges at rest; one each: m³, how full of flesh
        readonly int[] cube;                // eight points each: the grid's cells
        readonly Vector3[] home;            // every point in the skin's space of that moment (world)
        // The skin: every one of its points hangs on up to 27 of the grid's.
        readonly int[] from, on;
        readonly float[] by;
        readonly int[] feel;                // the skin's points that touch things
        readonly int[] roundFrom, round;    // the points round each point, itself too: a neighbourhood of up to 27
        readonly float[] roundAt;           // three each: where they are at rest, from the middle of them
        readonly float[] roundInv;          // six for each neighbourhood: what turns their places now into how it is stretched
        readonly float[] evenAt;            // three for each point: where its neighbourhoods would have it
        readonly int[] evenOf;
        readonly float[] bend;              // nine for each point of the grid: how it is stretched and turned there (Normals)

        public int Points => count;
        public int Pyramids => volume.Length;
        public int Feelers => feel.Length;
        public int Hangs => on.Length;
        public float Weight { get; private set; }
        /// <summary>m³ of flesh found inside the skin.</summary>
        public float Flesh { get; private set; }

        const int Lines = 4;                // each way through a cell, to see how much flesh is in it
        const int MostCrossings = 40;

        /// <param name="skin">the skin's points, world</param>
        /// <param name="faces">its triangles</param>
        /// <param name="turn">how the grid lies: its y along the body</param>
        /// <param name="cell">m between two points of the grid</param>
        public JellyFlesh(List<Vector3> skin, int[] faces, Quaternion turn, float cell, float feelEvery)
        {
            int points = skin.Count;
            Quaternion back = Quaternion.Inverse(turn);
            var at = new Vector3[points];
            Vector3 low = Vector3.one * float.MaxValue, high = -low;
            for (int i = 0; i < points; i++)
            {
                Vector3 p = at[i] = back * skin[i];
                low = Vector3.Min(low, p);
                high = Vector3.Max(high, p);
            }
            Vector3 size = high - low + Vector3.one * 0.002f;
            int nx = Mathf.Max(1, Mathf.CeilToInt(size.x / cell)), ny = Mathf.Max(1, Mathf.CeilToInt(size.y / cell)), nz = Mathf.Max(1, Mathf.CeilToInt(size.z / cell));
            Vector3 start = (low + high) * 0.5f - new Vector3(nx, ny, nz) * (cell * 0.5f);
            for (int i = 0; i < points; i++) at[i] = (at[i] - start) / cell;      // now in cells

            // ---- how much of every cell is flesh: lines along x, the skin's faces they cross, in and out
            var full = new float[nx * ny * nz];
            int lj = ny * Lines, lk = nz * Lines;
            var crossAt = new float[lj * lk * MostCrossings];
            var crossWay = new sbyte[lj * lk * MostCrossings];
            var crossed = new int[lj * lk];
            for (int f = 0; f < faces.Length; f += 3)
            {
                Vector3 a = at[faces[f]], b = at[faces[f + 1]], c = at[faces[f + 2]];
                float area = (b.y - a.y) * (c.z - a.z) - (b.z - a.z) * (c.y - a.y);
                if (area > -1e-9f && area < 1e-9f) continue;
                float inv = 1f / area;
                float y0 = Mathf.Min(a.y, Mathf.Min(b.y, c.y)) * Lines - 0.5f, y1 = Mathf.Max(a.y, Mathf.Max(b.y, c.y)) * Lines - 0.5f;
                float z0 = Mathf.Min(a.z, Mathf.Min(b.z, c.z)) * Lines - 0.5f, z1 = Mathf.Max(a.z, Mathf.Max(b.z, c.z)) * Lines - 0.5f;
                for (int j = Mathf.Max(0, Mathf.CeilToInt(y0 - 0.01f)); j <= y1 && j < lj; j++)
                    for (int k = Mathf.Max(0, Mathf.CeilToInt(z0 - 0.01f)); k <= z1 && k < lk; k++)
                    {
                        float y = (j + 0.5f) / Lines + 0.00137f, z = (k + 0.5f) / Lines + 0.00219f;
                        float u = ((b.y - y) * (c.z - z) - (b.z - z) * (c.y - y)) * inv, w = ((c.y - y) * (a.z - z) - (c.z - z) * (a.y - y)) * inv, r = 1f - u - w;
                        if (u < 0f || w < 0f || r < 0f) continue;
                        int line = j * lk + k, n = crossed[line];
                        if (n >= MostCrossings) continue;
                        crossAt[line * MostCrossings + n] = u * a.x + w * b.x + r * c.x;
                        crossWay[line * MostCrossings + n] = area > 0f ? (sbyte)1 : (sbyte)-1;
                        crossed[line] = n + 1;
                    }
            }
            for (int j = 0; j < lj; j++)
                for (int k = 0; k < lk; k++)
                {
                    int line = j * lk + k, n = crossed[line], o = line * MostCrossings;
                    for (int i = 1; i < n; i++)
                        for (int s = i; s > 0 && crossAt[o + s] < crossAt[o + s - 1]; s--)
                        {
                            (crossAt[o + s], crossAt[o + s - 1]) = (crossAt[o + s - 1], crossAt[o + s]);
                            (crossWay[o + s], crossWay[o + s - 1]) = (crossWay[o + s - 1], crossWay[o + s]);
                        }
                    int inside = 0;
                    for (int i = 0; i + 1 < n; i++)
                    {
                        inside += crossWay[o + i];
                        if (inside == 0) continue;
                        float p = crossAt[o + i], q = crossAt[o + i + 1];
                        for (int cx = Mathf.Max(0, (int)p); cx < nx && cx < q; cx++)
                            full[(cx * ny + j / Lines) * nz + k / Lines] += (Mathf.Min(q, cx + 1f) - Mathf.Max(p, cx)) / (Lines * Lines);
                    }
                }
            var needed = new bool[full.Length];
            for (int i = 0; i < points; i++)
            {
                Vector3 p = at[i];
                needed[(Mathf.Clamp((int)p.x, 0, nx - 1) * ny + Mathf.Clamp((int)p.y, 0, ny - 1)) * nz + Mathf.Clamp((int)p.z, 0, nz - 1)] = true;
            }

            // ---- its points and pyramids
            var index = new int[(nx + 1) * (ny + 1) * (nz + 1)];
            int Corner(int i, int j, int k) => (i * (ny + 1) + j) * (nz + 1) + k;
            var where = new List<Vector3>();
            var mass = new List<float>();
            var cubes = new List<int>();
            var four = new List<int>();
            var which = new List<int>();
            var fill = new List<float>();
            float cellVolume = cell * cell * cell;
            var c8 = new int[8];
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < ny; j++)
                    for (int k = 0; k < nz; k++)
                    {
                        float part = Mathf.Clamp01(full[(i * ny + j) * nz + k]);
                        if (part < 0.03f && !needed[(i * ny + j) * nz + k]) continue;
                        Flesh += part * cellVolume;
                        part = Mathf.Max(part, 0.15f);
                        for (int n = 0; n < 8; n++)
                        {
                            int o = Corner(i + (n & 1), j + (n >> 1 & 1), k + (n >> 2 & 1));
                            if (index[o] == 0)
                            {
                                where.Add(new Vector3(i + (n & 1), j + (n >> 1 & 1), k + (n >> 2 & 1)));
                                mass.Add(0f);
                                index[o] = where.Count;
                            }
                            c8[n] = index[o] - 1;
                            mass[c8[n]] += part * cellVolume / 8f;
                            cubes.Add(c8[n]);
                        }
                        // Five pyramids to a cube, the other way round in every second one, so that their edges meet.
                        int[] cut = ((i + j + k) & 1) == 0 ? EvenCut : OddCut;
                        for (int n = 0; n < 20; n++) { four.Add(c8[cut[n]]); which.Add(cut[n]); }
                        for (int n = 0; n < 5; n++) fill.Add(part);
                    }
            count = where.Count;
            x = new float[count * 3];
            was = new float[count * 3];
            v = new float[count * 3];
            light = new float[count];
            bend = new float[count * 9];
            home = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                Vector3 p = home[i] = turn * (start + where[i] * cell);
                x[i * 3] = p.x;
                x[i * 3 + 1] = p.y;
                x[i * 3 + 2] = p.z;
                light[i] = 1f / mass[i];
                Weight += mass[i];
            }
            var ringFrom = new int[count + 1];
            var ring = new List<int>(count * 20);
            for (int p = 0; p < count; p++)
            {
                int ci = Mathf.RoundToInt(where[p].x), cj = Mathf.RoundToInt(where[p].y), ck = Mathf.RoundToInt(where[p].z);
                for (int i = Mathf.Max(0, ci - 1); i <= ci + 1 && i <= nx; i++)
                    for (int j = Mathf.Max(0, cj - 1); j <= cj + 1 && j <= ny; j++)
                        for (int k = Mathf.Max(0, ck - 1); k <= ck + 1 && k <= nz; k++)
                            if (index[Corner(i, j, k)] > 0) ring.Add(index[Corner(i, j, k)] - 1);
                ringFrom[p + 1] = ring.Count;
            }
            roundFrom = ringFrom;
            round = ring.ToArray();
            roundAt = new float[round.Length * 3];
            roundInv = new float[count * 6];
            evenAt = new float[count * 3];
            evenOf = new int[count];
            foreach (int p in round) evenOf[p]++;
            cube = cubes.ToArray();
            pyramid = four.ToArray();
            corner = which.ToArray();
            share = fill.ToArray();
            volume = new float[share.Length];
            rest = new float[share.Length * 9];
            Rest(home);
            Tie(back);

            // ---- the skin on the grid: smooth over three points each way, and exact for whatever only moves, turns or stretches it
            from = new int[points + 1];
            var who = new List<int>(points * 16);
            var how = new List<float>(points * 16);
            var near = new int[27];
            var off = new Vector3[27];
            var weight = new float[27];
            for (int p = 0; p < points; p++)
            {
                Vector3 a = at[p];
                int bx = Mathf.FloorToInt(a.x - 0.5f), byy = Mathf.FloorToInt(a.y - 0.5f), bz = Mathf.FloorToInt(a.z - 0.5f), n = 0;
                float m0 = 0f, mx = 0f, my = 0f, mz = 0f, xx = 0f, yy = 0f, zz = 0f, xy = 0f, xz = 0f, yz = 0f;
                for (int i = bx; i < bx + 3; i++)
                    for (int j = byy; j < byy + 3; j++)
                        for (int k = bz; k < bz + 3; k++)
                        {
                            if (i < 0 || j < 0 || k < 0 || i > nx || j > ny || k > nz) continue;
                            int o = index[Corner(i, j, k)];
                            if (o == 0) continue;
                            Vector3 d = new Vector3(i - a.x, j - a.y, k - a.z);
                            float t = Hat(d.x) * Hat(d.y) * Hat(d.z);
                            if (t < 1e-5f) continue;
                            near[n] = o - 1;
                            off[n] = d;
                            weight[n++] = t;
                            m0 += t;
                            mx += t * d.x; my += t * d.y; mz += t * d.z;
                            xx += t * d.x * d.x; yy += t * d.y * d.y; zz += t * d.z * d.z;
                            xy += t * d.x * d.y; xz += t * d.x * d.z; yz += t * d.y * d.z;
                        }
                // a + b·d for each, so that they add up to one and to the point itself
                float c00 = yy * zz - yz * yz, c01 = xz * yz - xy * zz, c02 = xy * yz - xz * yy, det = xx * c00 + xy * c01 + xz * c02;
                Vector3 b = Vector3.zero;
                if (Mathf.Abs(det) > 1e-9f)
                {
                    float c11 = xx * zz - xz * xz, c12 = xy * xz - xx * yz, c22 = xx * yy - xy * xy;
                    b = new Vector3(c00 * mx + c01 * my + c02 * mz, c01 * mx + c11 * my + c12 * mz, c02 * mx + c12 * my + c22 * mz) / -det;
                }
                float scale = 1f / (m0 + b.x * mx + b.y * my + b.z * mz), all = 0f;
                for (int i = 0; i < n; i++)
                {
                    float w = weight[i] *= (1f + Vector3.Dot(b, off[i])) * scale;
                    if (w > 0.008f || w < -0.008f) all += w;
                }
                for (int i = 0; i < n; i++)
                {
                    float w = weight[i];
                    if (w <= 0.008f && w >= -0.008f) continue;      // (what does nothing is not worth its time)
                    who.Add(near[i]);
                    how.Add(w / all);
                }
                from[p + 1] = who.Count;
            }
            on = who.ToArray();
            by = how.ToArray();

            // ---- and the points of it that touch things, one every so often
            var taken = new HashSet<long>();
            var picks = new List<int>();
            float every = cell / Mathf.Max(0.01f, feelEvery);
            for (int p = 0; p < points; p++)
            {
                Vector3 a = at[p] * every;
                if (taken.Add((((long)a.x + 4) << 40) | (((long)a.y + 4) << 20) | ((long)a.z + 4))) picks.Add(p);
            }
            feel = picks.ToArray();
            floorAt = new float[feel.Length];
            floorUp = new Vector3[feel.Length];
            floorHere = new bool[feel.Length];
            wallAt = new float[feel.Length];
            wallUp = new Vector3[feel.Length];
            wallHere = new bool[feel.Length];
        }

        /// <summary>Another lump of the same mould: all that never changes is shared.</summary>
        public JellyFlesh(JellyFlesh of)
        {
            count = of.count;
            light = of.light;
            pyramid = of.pyramid;
            corner = of.corner;
            rest = of.rest;
            volume = of.volume;
            share = of.share;
            cube = of.cube;
            home = of.home;
            tied = of.tied;
            tiedFar = of.tiedFar;
            from = of.from;
            on = of.on;
            by = of.by;
            feel = of.feel;
            roundFrom = of.roundFrom;
            round = of.round;
            roundAt = of.roundAt;
            roundInv = of.roundInv;
            evenOf = of.evenOf;
            Weight = of.Weight;
            Flesh = of.Flesh;
            x = (float[])of.x.Clone();
            was = new float[x.Length];
            v = new float[x.Length];
            evenAt = new float[x.Length];
            bend = new float[of.bend.Length];
            floorAt = new float[feel.Length];
            floorUp = new Vector3[feel.Length];
            floorHere = new bool[feel.Length];
            wallAt = new float[feel.Length];
            wallUp = new Vector3[feel.Length];
            wallHere = new bool[feel.Length];
        }

        /// <summary>That point of the grid is there now, and goes this fast.</summary>
        public void Put(int i, Vector3 at, Vector3 speed)
        {
            i *= 3;
            x[i] = at.x; x[i + 1] = at.y; x[i + 2] = at.z;
            v[i] = speed.x; v[i + 1] = speed.y; v[i + 2] = speed.z;
        }

        // Limp, but not to be drawn out: no point gets farther from the middle of all of it, nor from that of its head or its body, than
        // this many times as far as it is at rest. Bent, folded and pressed flat it may be as it likes. (Long range attachments, Kim,
        // Chentanez, Mueller 2012.)
        public float Reach;                 // 0: as far as its strength lets it
        int[][] tied;
        float[][] tiedFar;

        void Tie(Quaternion back)
        {
            float low = float.MaxValue, high = float.MinValue;
            for (int i = 0; i < count; i++) { float y = (back * home[i]).y; low = Mathf.Min(low, y); high = Mathf.Max(high, y); }
            float neck = Mathf.Lerp(low, high, 0.66f);
            tied = new int[3][];
            tiedFar = new float[3][];
            for (int t = 0; t < 3; t++)
            {
                var of = new List<int>();
                for (int i = 0; i < count; i++) if (t == 0 || ((back * home[i]).y > neck) == (t == 1)) of.Add(i);
                Vector3 c = Vector3.zero;
                float m = 0f;
                foreach (int i in of) { c += home[i] / light[i]; m += 1f / light[i]; }
                c /= Mathf.Max(1e-9f, m);
                tied[t] = of.ToArray();
                tiedFar[t] = new float[of.Count];
                for (int k = 0; k < of.Count; k++) tiedFar[t][k] = (home[of[k]] - c).magnitude;
            }
        }

        void HoldTogether()
        {
            for (int t = 0; t < tied.Length; t++)
            {
                var of = tied[t];
                var far = tiedFar[t];
                float m = 0f, cx = 0f, cy = 0f, cz = 0f, gx = 0f, gy = 0f, gz = 0f;
                for (int k = 0; k < of.Length; k++)
                {
                    int i = of[k], o = i * 3;
                    float w = 1f / light[i];
                    m += w;
                    cx += x[o] * w; cy += x[o + 1] * w; cz += x[o + 2] * w;
                }
                if (m <= 0f) continue;
                m = 1f / m;
                cx *= m; cy *= m; cz *= m;
                for (int k = 0; k < of.Length; k++)
                {
                    int i = of[k], o = i * 3;
                    float dx = x[o] - cx, dy = x[o + 1] - cy, dz = x[o + 2] - cz, most = far[k] * Reach + 0.02f, d = dx * dx + dy * dy + dz * dz;
                    if (d <= most * most) continue;
                    d = (most / Mathf.Sqrt(d) - 1f) * 0.5f;
                    dx *= d; dy *= d; dz *= d;
                    x[o] += dx; x[o + 1] += dy; x[o + 2] += dz;
                    d = 1f / light[i];
                    gx += dx * d; gy += dy * d; gz += dz * d;
                }
                gx *= m; gy *= m; gz *= m;
                for (int k = 0; k < of.Length; k++) { int o = of[k] * 3; x[o] -= gx; x[o + 1] -= gy; x[o + 2] -= gz; }
            }
        }

        /// <summary>All of it goes this much faster.</summary>
        public void Kick(Vector3 speed)
        {
            for (int o = 0; o < v.Length; o += 3) { v[o] += speed.x; v[o + 1] += speed.y; v[o + 2] += speed.z; }
        }

        static float Hat(float d)
        {
            d = Mathf.Abs(d);
            return d < 0.5f ? 0.75f - d * d : d < 1.5f ? 0.5f * (1.5f - d) * (1.5f - d) : 0f;
        }

        static readonly int[] EvenCut = { 1, 2, 4, 7, 0, 1, 2, 4, 3, 1, 7, 2, 5, 1, 4, 7, 6, 2, 7, 4 };
        static readonly int[] OddCut = { 0, 3, 5, 6, 1, 0, 5, 3, 2, 0, 3, 6, 4, 0, 6, 5, 7, 3, 5, 6 };

        /// <summary>The shape it holds to: where each of its points is at rest.</summary>
        void Rest(Vector3[] at)
        {
            for (int i = 0; i < volume.Length; i++)
            {
                int o = i * 4;
                if (Vector3.Dot(Vector3.Cross(at[pyramid[o + 1]] - at[pyramid[o]], at[pyramid[o + 2]] - at[pyramid[o]]), at[pyramid[o + 3]] - at[pyramid[o]]) < 0f)
                {
                    (pyramid[o + 2], pyramid[o + 3]) = (pyramid[o + 3], pyramid[o + 2]);
                    (corner[o + 2], corner[o + 3]) = (corner[o + 3], corner[o + 2]);
                }
                Vector3 p = at[pyramid[o]], a = at[pyramid[o + 1]] - p, b = at[pyramid[o + 2]] - p, c = at[pyramid[o + 3]] - p;
                Vector3 bc = Vector3.Cross(b, c), ca = Vector3.Cross(c, a), ab = Vector3.Cross(a, b);
                float six = Vector3.Dot(a, bc), inv = 1f / six;
                volume[i] = six / 6f;
                int q = i * 9;
                rest[q] = bc.x * inv; rest[q + 1] = bc.y * inv; rest[q + 2] = bc.z * inv;
                rest[q + 3] = ca.x * inv; rest[q + 4] = ca.y * inv; rest[q + 5] = ca.z * inv;
                rest[q + 6] = ab.x * inv; rest[q + 7] = ab.y * inv; rest[q + 8] = ab.z * inv;
            }
            for (int c = 0; c < count; c++)
            {
                Vector3 mid = Vector3.zero;
                float m = 0f, xx = 0f, yy = 0f, zz = 0f, xy = 0f, xz = 0f, yz = 0f;
                for (int n = roundFrom[c]; n < roundFrom[c + 1]; n++)
                {
                    float w = 1f / light[round[n]];
                    m += w;
                    mid += at[round[n]] * w;
                }
                mid /= m;
                for (int n = roundFrom[c]; n < roundFrom[c + 1]; n++)
                {
                    float w = 1f / light[round[n]];
                    Vector3 d = at[round[n]] - mid;
                    roundAt[n * 3] = d.x; roundAt[n * 3 + 1] = d.y; roundAt[n * 3 + 2] = d.z;
                    xx += w * d.x * d.x; yy += w * d.y * d.y; zz += w * d.z * d.z; xy += w * d.x * d.y; xz += w * d.x * d.z; yz += w * d.y * d.z;
                }
                float some = (xx + yy + zz) * 0.002f;
                xx += some; yy += some; zz += some;
                float c00 = yy * zz - yz * yz, c01 = xz * yz - xy * zz, c02 = xy * yz - xz * yy, det = 1f / (xx * c00 + xy * c01 + xz * c02);
                int o = c * 6;
                roundInv[o] = c00 * det; roundInv[o + 1] = c01 * det; roundInv[o + 2] = c02 * det;
                roundInv[o + 3] = (xx * zz - xz * xz) * det; roundInv[o + 4] = (xy * xz - xx * yz) * det; roundInv[o + 5] = (xx * yy - xy * xy) * det;
            }
        }

        // ---------------------------------------------------------------- moving it

        public Vector3 Home(int i) => home[i];
        /// <summary>How much of what is round that point is flesh: 1 deep inside, less at the skin.</summary>
        public float Full(int i, float cell) => Mathf.Clamp01(1f / (light[i] * cell * cell * cell));
        public Vector3 At(int i) => new Vector3(x[i * 3], x[i * 3 + 1], x[i * 3 + 2]);
        public float Mass(int i) => 1f / light[i];

        /// <summary>Its middle, and how fast that goes.</summary>
        public Vector3 Middle(out Vector3 speed)
        {
            Vector3 m = Vector3.zero;
            speed = Vector3.zero;
            for (int i = 0; i < count; i++)
            {
                float w = 1f / light[i];
                m += new Vector3(x[i * 3], x[i * 3 + 1], x[i * 3 + 2]) * w;
                speed += new Vector3(v[i * 3], v[i * 3 + 1], v[i * 3 + 2]) * w;
            }
            speed /= Weight;
            return m / Weight;
        }

        /// <summary>What it is pulled back to, point by point, by its own bones: 0 none, else 1/s² (how fast it would swing on it).</summary>
        public Vector3[] PullTo;
        public float[] PullNow;         // 0 to 1: how much each is pulled there now
        public float[] FirmNow;         // 0 to 1: and how much of its strength each has back (Firm)
        public float Pull;
        public float PullUp = 1f;       // the share of it up and down, for what is hardly pulled: under 1 it sags and bobs on its own strength
        public float PullReach = 1e3f;  // m: from farther off it is pulled no harder (it would be drawn out long)
        public float PullCalm;          // 1/s: how fast what is pulled back comes to rest there
        public float SwayCalm;          // 1/s: and how fast what has its strength back stops swaying
        public Vector3 PullSpeed;       // (there: this fast itself)
        public float Firm;              // and how hard what has all of it back holds its shape (Shape: what has none)
        float[] shapeOf;                // one for each cube

        /// <summary>Somebody who stands in its way: thick at every height as it is, round its own axis.</summary>
        public sealed class Post
        {
            public Vector3 foot, up = Vector3.up, going;    // its lowest point, its axis, its speed
            public float tall;
            public float[] thick = new float[18];           // m from the axis, from the foot to the top
        }
        public Post Against;
        public float AgainstGrip = 0.05f, FloorGrip = 0.3f;     // how much each holds it back as it slides
        /// <summary>How hard it struck the post and the floor in the last <see cref="Step"/> (m/s of the points that did, all together).</summary>
        public float Struck, Landed;
        public bool Touching;

        readonly float[] floorAt;           // for each feeler: the floor under it (Floors)
        readonly Vector3[] floorUp;
        readonly bool[] floorHere;
        readonly float[] wallAt;            // and the wall on its side of the lump (Wall)
        readonly Vector3[] wallUp;
        readonly bool[] wallHere;

        Vector3[] feltAt;

        /// <summary>Where the feelers are now: looked up once, for <see cref="FeelAt"/>.</summary>
        public void Feel()
        {
            if (feltAt == null) feltAt = new Vector3[feel.Length];
            for (int i = 0; i < feltAt.Length; i++) feltAt[i] = Feeler(i);
        }

        public Vector3 FeelAt(int i) => feltAt[i];

        Vector3 Feeler(int i)
        {
            Vector3 p = Vector3.zero;
            int s = feel[i];
            for (int j = from[s]; j < from[s + 1]; j++)
            {
                int o = on[j] * 3;
                float w = by[j];
                p.x += x[o] * w; p.y += x[o + 1] * w; p.z += x[o + 2] * w;
            }
            return p;
        }

        /// <summary>The floor under a feeler: a point of it and the way it faces.</summary>
        public void Floor(int i, bool here, Vector3 at, Vector3 up)
        {
            floorHere[i] = here;
            floorUp[i] = up;
            floorAt[i] = Vector3.Dot(at, up);
        }

        /// <summary>The wall beside a feeler, in the same way.</summary>
        public void Wall(int i, bool here, Vector3 at, Vector3 up)
        {
            wallHere[i] = here;
            wallUp[i] = up;
            wallAt[i] = Vector3.Dot(at, up);
        }

        public void Step(float dt, int parts)
        {
            float h = dt / parts, back = 1f / h;
            Struck = Landed = 0f;
            Touching = false;
            float slow = 1f - Mathf.Exp(-Thick * h);
            Vector3 fall = (Fall + Push) * h;
            if (shapeOf == null) shapeOf = new float[cube.Length / 8];
            for (int c = 0; c < shapeOf.Length; c++)
            {
                float has = 0f;
                if (Pull > 0f && FirmNow != null)
                {
                    for (int n = 0; n < 8; n++) has += FirmNow[cube[c * 8 + n]];
                    has /= 8f;
                }
                shapeOf[c] = Shape + (Firm - Shape) * has;
            }
            for (int part = 0; part < parts; part++)
            {
                for (int i = 0, o = 0; i < count; i++, o += 3)
                {
                    v[o] += fall.x; v[o + 1] += fall.y; v[o + 2] += fall.z;
                    was[o] = x[o]; was[o + 1] = x[o + 1]; was[o + 2] = x[o + 2];
                    x[o] += v[o] * h; x[o + 1] += v[o + 1] * h; x[o + 2] += v[o + 2] * h;
                }
                if (Pull > 0f && PullTo != null)
                    for (int i = 0, o = 0; i < count; i++, o += 3)
                    {
                        float k = Pull * PullNow[i] * h * h;
                        k /= 1f + k;
                        Vector3 to = PullTo[i];
                        float dx = to.x - x[o], dy = to.y - x[o + 1], dz = to.z - x[o + 2], far = dx * dx + dy * dy + dz * dz;
                        if (far > PullReach * PullReach) k *= PullReach / Mathf.Sqrt(far);
                        x[o] += dx * k; x[o + 1] += dy * k * Mathf.Lerp(PullUp, 1f, PullNow[i]); x[o + 2] += dz * k;
                    }
                Hold(h, (part & 1) == 0);
                if (Even > 0f && (part & 1) == 0) Evenly(Even);
                if (Reach > 0f) HoldTogether();
                Touch(h);
                for (int o = 0; o < x.Length; o++) v[o] = (x[o] - was[o]) * back;
                Calm(slow);
                if (Pull > 0f && PullNow != null)
                    for (int i = 0, o = 0; i < count; i++, o += 3)
                    {
                        float k = (PullCalm * PullNow[i] * PullNow[i] + SwayCalm * FirmNow[i]) * h;
                        k /= 1f + k;
                        v[o] += (PullSpeed.x - v[o]) * k; v[o + 1] += (PullSpeed.y - v[o + 1]) * k; v[o + 2] += (PullSpeed.z - v[o + 2]) * k;
                    }
            }
        }

        /// <summary>
        /// Every pyramid pulls at its four points, for its shape and against being turned inside out; then every cube of five keeps
        /// its volume as one. (Each pyramid keeping its own would lock them all: as good as no way left for any point to give.)
        /// </summary>
        void Hold(float h, bool forward)
        {
            const float target = 1f + 1f / 3f;
            float back = 1f / (h * h), softVolume = back / Volume;
            int cubes = cube.Length / 8;
            for (int step = 0; step < cubes; step++)
            {
                int at = forward ? step : cubes - 1 - step;
                float softShape = back / shapeOf[at], softEach = softShape / 3f, limit = Limit / 3f;
                at *= 5;
                for (int i = at; i < at + 5; i++)
                {
                    int p = i * 4, q = i * 9;
                    int a = pyramid[p], b = pyramid[p + 1], c = pyramid[p + 2], d = pyramid[p + 3];
                    float wa = light[a], wb = light[b], wc = light[c], wd = light[d], size = 1f / (volume[i] * share[i]);
                    a *= 3; b *= 3; c *= 3; d *= 3;
                    float q0 = rest[q], q1 = rest[q + 1], q2 = rest[q + 2], q3 = rest[q + 3], q4 = rest[q + 4], q5 = rest[q + 5], q6 = rest[q + 6], q7 = rest[q + 7], q8 = rest[q + 8];
                    for (int turn = 0; turn < 2; turn++)
                    {
                        float x0 = x[a], y0 = x[a + 1], z0 = x[a + 2];
                        float ax = x[b] - x0, ay = x[b + 1] - y0, az = x[b + 2] - z0;
                        float bx = x[c] - x0, by_ = x[c + 1] - y0, bz = x[c + 2] - z0;
                        float cx = x[d] - x0, cy = x[d + 1] - y0, cz = x[d + 2] - z0;
                        // F's three columns: how the rest's x, y and z lie now
                        float f0 = ax * q0 + bx * q3 + cx * q6, f1 = ay * q0 + by_ * q3 + cy * q6, f2 = az * q0 + bz * q3 + cz * q6;
                        float f3 = ax * q1 + bx * q4 + cx * q7, f4 = ay * q1 + by_ * q4 + cy * q7, f5 = az * q1 + bz * q4 + cz * q7;
                        float f6 = ax * q2 + bx * q5 + cx * q8, f7 = ay * q2 + by_ * q5 + cy * q8, f8 = az * q2 + bz * q5 + cz * q8;
                        float value, soft, g0, g1, g2, g3, g4, g5, g6, g7, g8;
                        if (turn == 0)
                        {
                            value = Mathf.Sqrt(f0 * f0 + f1 * f1 + f2 * f2 + f3 * f3 + f4 * f4 + f5 * f5 + f6 * f6 + f7 * f7 + f8 * f8);
                            if (value < 1e-6f) continue;
                            float r = 1f / value;
                            g0 = f0 * r; g1 = f1 * r; g2 = f2 * r; g3 = f3 * r; g4 = f4 * r; g5 = f5 * r; g6 = f6 * r; g7 = f7 * r; g8 = f8 * r;
                            soft = softShape * size / (1f + limit * Mathf.Max(0f, value * value - 3f));
                        }
                        else
                        {
                            g0 = f4 * f8 - f5 * f7; g1 = f5 * f6 - f3 * f8; g2 = f3 * f7 - f4 * f6;
                            g3 = f7 * f2 - f8 * f1; g4 = f8 * f0 - f6 * f2; g5 = f6 * f1 - f7 * f0;
                            g6 = f1 * f5 - f2 * f4; g7 = f2 * f3 - f0 * f5; g8 = f0 * f4 - f1 * f3;
                            value = f0 * g0 + f1 * g1 + f2 * g2 - target;
                            soft = softEach * size;
                        }
                        float bgx = g0 * q0 + g3 * q1 + g6 * q2, bgy = g1 * q0 + g4 * q1 + g7 * q2, bgz = g2 * q0 + g5 * q1 + g8 * q2;
                        float cgx = g0 * q3 + g3 * q4 + g6 * q5, cgy = g1 * q3 + g4 * q4 + g7 * q5, cgz = g2 * q3 + g5 * q4 + g8 * q5;
                        float dgx = g0 * q6 + g3 * q7 + g6 * q8, dgy = g1 * q6 + g4 * q7 + g7 * q8, dgz = g2 * q6 + g5 * q7 + g8 * q8;
                        float agx = -bgx - cgx - dgx, agy = -bgy - cgy - dgy, agz = -bgz - cgz - dgz;
                        float sum = wa * (agx * agx + agy * agy + agz * agz) + wb * (bgx * bgx + bgy * bgy + bgz * bgz)
                                  + wc * (cgx * cgx + cgy * cgy + cgz * cgz) + wd * (dgx * dgx + dgy * dgy + dgz * dgz) + soft;
                        float l = -value / sum, la = l * wa, lb = l * wb, lc = l * wc, ld = l * wd;
                        x[a] += agx * la; x[a + 1] += agy * la; x[a + 2] += agz * la;
                        x[b] += bgx * lb; x[b + 1] += bgy * lb; x[b + 2] += bgz * lb;
                        x[c] += cgx * lc; x[c + 1] += cgy * lc; x[c + 2] += cgz * lc;
                        x[d] += dgx * ld; x[d + 1] += dgy * ld; x[d + 2] += dgz * ld;
                    }
                }
                Whole(at, softVolume);
            }
        }

        readonly float[] pull = new float[24];      // of a cube's volume at its eight points

        void Whole(int at, float softVolume)
        {
            int c8 = at / 5 * 8;
            System.Array.Clear(pull, 0, 24);
            float now = 0f, full = 0f;
            for (int i = at, n = 0; i < at + 5; i++, n += 4)
            {
                int p = i * 4, sa = corner[p] * 3, sb = corner[p + 1] * 3, sc = corner[p + 2] * 3, sd = corner[p + 3] * 3;
                int a = pyramid[p] * 3, b = pyramid[p + 1] * 3, c = pyramid[p + 2] * 3, d = pyramid[p + 3] * 3;
                float x0 = x[a], y0 = x[a + 1], z0 = x[a + 2];
                float ax = x[b] - x0, ay = x[b + 1] - y0, az = x[b + 2] - z0, bx = x[c] - x0, by_ = x[c + 1] - y0, bz = x[c + 2] - z0, cx = x[d] - x0, cy = x[d + 1] - y0, cz = x[d + 2] - z0;
                float bcx = by_ * cz - bz * cy, bcy = bz * cx - bx * cz, bcz = bx * cy - by_ * cx;
                float cax = cy * az - cz * ay, cay = cz * ax - cx * az, caz = cx * ay - cy * ax;
                float abx = ay * bz - az * by_, aby = az * bx - ax * bz, abz = ax * by_ - ay * bx;
                now += ax * bcx + ay * bcy + az * bcz;
                full += volume[i];
                pull[sb] += bcx; pull[sb + 1] += bcy; pull[sb + 2] += bcz;
                pull[sc] += cax; pull[sc + 1] += cay; pull[sc + 2] += caz;
                pull[sd] += abx; pull[sd + 1] += aby; pull[sd + 2] += abz;
                pull[sa] -= bcx + cax + abx; pull[sa + 1] -= bcy + cay + aby; pull[sa + 2] -= bcz + caz + abz;
            }
            float r = 1f / (6f * full), sum = softVolume / (full * share[at]);
            for (int n = 0; n < 8; n++) sum += light[cube[c8 + n]] * (pull[n * 3] * pull[n * 3] + pull[n * 3 + 1] * pull[n * 3 + 1] + pull[n * 3 + 2] * pull[n * 3 + 2]) * r * r;
            float l = -(now * r - 1f) / sum * r;
            for (int n = 0; n < 8; n++)
            {
                int o = cube[c8 + n];
                float w = l * light[o];
                o *= 3;
                x[o] += pull[n * 3] * w; x[o + 1] += pull[n * 3 + 1] * w; x[o + 2] += pull[n * 3 + 2] * w;
            }
        }

        /// <summary>
        /// Flesh does not crease like cloth: what is round a point gives way together. Each neighbourhood is moved, turned, stretched
        /// and slanted as a whole as well as it can be, and every point drawn to where its neighbourhoods would have it.
        /// </summary>
        void Evenly(float much)
        {
            System.Array.Clear(evenAt, 0, evenAt.Length);
            for (int c = 0; c < count; c++)
            {
                int from_ = roundFrom[c], to = roundFrom[c + 1];
                float m = 0f, cx = 0f, cy = 0f, cz = 0f;
                for (int n = from_; n < to; n++)
                {
                    int i = round[n], o = i * 3;
                    float w = 1f / light[i];
                    m += w;
                    cx += x[o] * w; cy += x[o + 1] * w; cz += x[o + 2] * w;
                }
                m = 1f / m;
                cx *= m; cy *= m; cz *= m;
                float p0 = 0f, p1 = 0f, p2 = 0f, p3 = 0f, p4 = 0f, p5 = 0f, p6 = 0f, p7 = 0f, p8 = 0f;
                for (int n = from_; n < to; n++)
                {
                    int i = round[n], o = i * 3, q = n * 3;
                    float w = 1f / light[i], ax = (x[o] - cx) * w, ay = (x[o + 1] - cy) * w, az = (x[o + 2] - cz) * w, rx = roundAt[q], ry = roundAt[q + 1], rz = roundAt[q + 2];
                    p0 += ax * rx; p1 += ax * ry; p2 += ax * rz;
                    p3 += ay * rx; p4 += ay * ry; p5 += ay * rz;
                    p6 += az * rx; p7 += az * ry; p8 += az * rz;
                }
                int k = c * 6;
                float i0 = roundInv[k], i1 = roundInv[k + 1], i2 = roundInv[k + 2], i3 = roundInv[k + 3], i4 = roundInv[k + 4], i5 = roundInv[k + 5];
                float a0 = p0 * i0 + p1 * i1 + p2 * i2, a1 = p0 * i1 + p1 * i3 + p2 * i4, a2 = p0 * i2 + p1 * i4 + p2 * i5;
                float a3 = p3 * i0 + p4 * i1 + p5 * i2, a4 = p3 * i1 + p4 * i3 + p5 * i4, a5 = p3 * i2 + p4 * i4 + p5 * i5;
                float a6 = p6 * i0 + p7 * i1 + p8 * i2, a7 = p6 * i1 + p7 * i3 + p8 * i4, a8 = p6 * i2 + p7 * i4 + p8 * i5;
                for (int n = from_; n < to; n++)
                {
                    int o = round[n] * 3, q = n * 3;
                    float rx = roundAt[q], ry = roundAt[q + 1], rz = roundAt[q + 2];
                    evenAt[o] += cx + a0 * rx + a1 * ry + a2 * rz;
                    evenAt[o + 1] += cy + a3 * rx + a4 * ry + a5 * rz;
                    evenAt[o + 2] += cz + a6 * rx + a7 * ry + a8 * rz;
                }
            }
            for (int i = 0, o = 0; i < count; i++, o += 3)
            {
                float r = 1f / evenOf[i];
                x[o] += (evenAt[o] * r - x[o]) * much; x[o + 1] += (evenAt[o + 1] * r - x[o + 1]) * much; x[o + 2] += (evenAt[o + 2] * r - x[o + 2]) * much;
            }
        }

        /// <summary>The skin's feelers out of the one it runs into, and out of the floor; what slides is held back a little.</summary>
        void Touch(float h)
        {
            var post = Against;
            for (int f = 0; f < feel.Length; f++)
            {
                int s = feel[f], j0 = from[s], j1 = from[s + 1];
                float px = 0f, py = 0f, pz = 0f, sum = 0f;
                for (int j = j0; j < j1; j++)
                {
                    int o = on[j];
                    float w = by[j];
                    sum += w * w * light[o];
                    o *= 3;
                    px += x[o] * w; py += x[o + 1] * w; pz += x[o + 2] * w;
                }
                for (int what = 0; what < 3; what++)
                {
                    float nx, ny, nz, deep, grip, gx = 0f, gy = 0f, gz = 0f;
                    if (what == 0)
                    {
                        if (post == null) continue;
                        float rx = px - post.foot.x, ry = py - post.foot.y, rz = pz - post.foot.z, high = rx * post.up.x + ry * post.up.y + rz * post.up.z;
                        if (high <= 0f || high >= post.tall) continue;
                        float sx = rx - post.up.x * high, sy = ry - post.up.y * high, sz = rz - post.up.z * high, far = Mathf.Sqrt(sx * sx + sy * sy + sz * sz);
                        float slot = high / post.tall * (post.thick.Length - 1);
                        int k = Mathf.Min((int)slot, post.thick.Length - 2);
                        float r = post.thick[k] + (post.thick[k + 1] - post.thick[k]) * (slot - k);
                        if (far >= r || far < 1e-5f) continue;
                        // Out along its face: a cone there, wider or narrower with the height.
                        float lean = -(post.thick[k + 1] - post.thick[k]) * (post.thick.Length - 1) / post.tall, len = 1f / Mathf.Sqrt(1f + lean * lean);
                        nx = (sx / far + post.up.x * lean) * len; ny = (sy / far + post.up.y * lean) * len; nz = (sz / far + post.up.z * lean) * len;
                        deep = (r - far) * len;
                        grip = AgainstGrip;
                        gx = post.going.x * h; gy = post.going.y * h; gz = post.going.z * h;
                        Touching = true;
                    }
                    else
                    {
                        if (what == 1 ? !floorHere[f] : !wallHere[f]) continue;
                        Vector3 up = what == 1 ? floorUp[f] : wallUp[f];
                        deep = (what == 1 ? floorAt[f] : wallAt[f]) - (px * up.x + py * up.y + pz * up.z);
                        if (deep <= 0f) continue;
                        nx = up.x; ny = up.y; nz = up.z;
                        grip = what == 1 ? FloorGrip : AgainstGrip;
                    }
                    float ox = 0f, oy = 0f, oz = 0f;
                    for (int j = j0; j < j1; j++)
                    {
                        int o = on[j] * 3;
                        float w = by[j];
                        ox += was[o] * w; oy += was[o + 1] * w; oz += was[o + 2] * w;
                    }
                    float mx = px - ox - gx, my = py - oy - gy, mz = pz - oz - gz, into = mx * nx + my * ny + mz * nz;
                    if (into < 0f) { if (what == 0) Struck -= into / h; else Landed -= into / h; }
                    // (no faster out than a jelly could swell: one that begins inside is not shot away)
                    deep = Mathf.Min(deep, Mathf.Max(-into, 0f) + 2.5f * h);
                    mx -= into * nx; my -= into * ny; mz -= into * nz;
                    float slid = Mathf.Sqrt(mx * mx + my * my + mz * mz), hold = slid > 1e-7f ? Mathf.Min(1f, grip * deep / slid) : 0f;
                    float dx = nx * deep - mx * hold, dy = ny * deep - my * hold, dz = nz * deep - mz * hold;
                    px += dx; py += dy; pz += dz;
                    dx /= sum; dy /= sum; dz /= sum;
                    for (int j = j0; j < j1; j++)
                    {
                        int o = on[j];
                        float w = by[j] * light[o];
                        o *= 3;
                        x[o] += dx * w; x[o + 1] += dy * w; x[o + 2] += dz * w;
                    }
                }
            }
        }

        /// <summary>Its viscosity: in every cell of the grid, what moves otherwise than the cell as a whole comes to rest. Nothing is lost of how all of it goes and turns.</summary>
        void Calm(float slow)
        {
            if (slow <= 0f) return;
            for (int c = 0; c < cube.Length; c += 8)
            {
                float m = 0f, cx = 0f, cy = 0f, cz = 0f, vx = 0f, vy = 0f, vz = 0f;
                for (int n = 0; n < 8; n++)
                {
                    int i = cube[c + n], o = i * 3;
                    float w = 1f / light[i];
                    m += w;
                    cx += x[o] * w; cy += x[o + 1] * w; cz += x[o + 2] * w;
                    vx += v[o] * w; vy += v[o + 1] * w; vz += v[o + 2] * w;
                }
                float r = 1f / m;
                cx *= r; cy *= r; cz *= r; vx *= r; vy *= r; vz *= r;
                float lx = 0f, ly = 0f, lz = 0f, xx = 0f, yy = 0f, zz = 0f, xy = 0f, xz = 0f, yz = 0f;
                for (int n = 0; n < 8; n++)
                {
                    int i = cube[c + n], o = i * 3;
                    float w = 1f / light[i], ax = x[o] - cx, ay = x[o + 1] - cy, az = x[o + 2] - cz, bx = (v[o] - vx) * w, by_ = (v[o + 1] - vy) * w, bz = (v[o + 2] - vz) * w;
                    lx += ay * bz - az * by_; ly += az * bx - ax * bz; lz += ax * by_ - ay * bx;
                    xx += w * (ay * ay + az * az); yy += w * (ax * ax + az * az); zz += w * (ax * ax + ay * ay);
                    xy -= w * ax * ay; xz -= w * ax * az; yz -= w * ay * az;
                }
                float c00 = yy * zz - yz * yz, c01 = xz * yz - xy * zz, c02 = xy * yz - xz * yy, det = xx * c00 + xy * c01 + xz * c02;
                float wx = 0f, wy = 0f, wz = 0f;
                if (det > 1e-20f)
                {
                    float c11 = xx * zz - xz * xz, c12 = xy * xz - xx * yz, c22 = xx * yy - xy * xy;
                    det = 1f / det;
                    wx = (c00 * lx + c01 * ly + c02 * lz) * det; wy = (c01 * lx + c11 * ly + c12 * lz) * det; wz = (c02 * lx + c12 * ly + c22 * lz) * det;
                }
                for (int n = 0; n < 8; n++)
                {
                    int o = cube[c + n] * 3;
                    float ax = x[o] - cx, ay = x[o + 1] - cy, az = x[o + 2] - cz;
                    v[o] += (vx + wy * az - wz * ay - v[o]) * slow;
                    v[o + 1] += (vy + wz * ax - wx * az - v[o + 1]) * slow;
                    v[o + 2] += (vz + wx * ay - wy * ax - v[o + 2]) * slow;
                }
            }
        }

        // ---------------------------------------------------------------- the skin

        /// <summary>Where the skin's points are now.</summary>
        public void Skin(List<Vector3> to)
        {
            for (int s = 0; s + 1 < from.Length; s++)
            {
                float px = 0f, py = 0f, pz = 0f;
                for (int j = from[s]; j < from[s + 1]; j++)
                {
                    int o = on[j] * 3;
                    float w = by[j];
                    px += x[o] * w; py += x[o + 1] * w; pz += x[o + 2] * w;
                }
                to[s] = new Vector3(px, py, pz);
            }
        }

        /// <summary>And which way they face: <paramref name="own"/> are their normals at rest (world).</summary>
        public void Normals(Vector3[] own, List<Vector3> to)
        {
            // For each point of the grid the mean of what its pyramids did, as normals feel it (the cofactors of F).
            System.Array.Clear(bend, 0, bend.Length);
            for (int i = 0; i < volume.Length; i++)
            {
                int p = i * 4, q = i * 9, a = pyramid[p] * 3, b = pyramid[p + 1] * 3, c = pyramid[p + 2] * 3, d = pyramid[p + 3] * 3;
                float x0 = x[a], y0 = x[a + 1], z0 = x[a + 2];
                float ax = x[b] - x0, ay = x[b + 1] - y0, az = x[b + 2] - z0, bx = x[c] - x0, by_ = x[c + 1] - y0, bz = x[c + 2] - z0, cx = x[d] - x0, cy = x[d + 1] - y0, cz = x[d + 2] - z0;
                float f0 = ax * rest[q] + bx * rest[q + 3] + cx * rest[q + 6], f1 = ay * rest[q] + by_ * rest[q + 3] + cy * rest[q + 6], f2 = az * rest[q] + bz * rest[q + 3] + cz * rest[q + 6];
                float f3 = ax * rest[q + 1] + bx * rest[q + 4] + cx * rest[q + 7], f4 = ay * rest[q + 1] + by_ * rest[q + 4] + cy * rest[q + 7], f5 = az * rest[q + 1] + bz * rest[q + 4] + cz * rest[q + 7];
                float f6 = ax * rest[q + 2] + bx * rest[q + 5] + cx * rest[q + 8], f7 = ay * rest[q + 2] + by_ * rest[q + 5] + cy * rest[q + 8], f8 = az * rest[q + 2] + bz * rest[q + 5] + cz * rest[q + 8];
                float k = volume[i] * share[i];
                float g0 = (f4 * f8 - f5 * f7) * k, g1 = (f5 * f6 - f3 * f8) * k, g2 = (f3 * f7 - f4 * f6) * k;
                float g3 = (f7 * f2 - f8 * f1) * k, g4 = (f8 * f0 - f6 * f2) * k, g5 = (f6 * f1 - f7 * f0) * k;
                float g6 = (f1 * f5 - f2 * f4) * k, g7 = (f2 * f3 - f0 * f5) * k, g8 = (f0 * f4 - f1 * f3) * k;
                for (int n = 0; n < 4; n++)
                {
                    int o = pyramid[p + n] * 9;
                    bend[o] += g0; bend[o + 1] += g1; bend[o + 2] += g2; bend[o + 3] += g3; bend[o + 4] += g4; bend[o + 5] += g5; bend[o + 6] += g6; bend[o + 7] += g7; bend[o + 8] += g8;
                }
            }
            for (int s = 0; s + 1 < from.Length; s++)
            {
                Vector3 n = own[s];
                float nx = 0f, ny = 0f, nz = 0f;
                for (int j = from[s]; j < from[s + 1]; j++)
                {
                    int o = on[j] * 9;
                    float w = by[j];
                    nx += (bend[o] * n.x + bend[o + 3] * n.y + bend[o + 6] * n.z) * w;
                    ny += (bend[o + 1] * n.x + bend[o + 4] * n.y + bend[o + 7] * n.z) * w;
                    nz += (bend[o + 2] * n.x + bend[o + 5] * n.y + bend[o + 8] * n.z) * w;
                }
                float len = nx * nx + ny * ny + nz * nz;
                if (len < 1e-24f) { to[s] = n; continue; }
                len = 1f / Mathf.Sqrt(len);
                to[s] = new Vector3(nx * len, ny * len, nz * len);
            }
        }

        /// <summary>The grid points round that one, itself too.</summary>
        public void Near(int i, System.Action<int> each)
        {
            for (int n = roundFrom[i]; n < roundFrom[i + 1]; n++) each(round[n]);
        }

        /// <summary>The grid points a point of the skin hangs on: for who wants to know which bones a grid point goes by.</summary>
        public void Share(int skinPoint, System.Action<int, float> each)
        {
            for (int j = from[skinPoint]; j < from[skinPoint + 1]; j++) if (by[j] > 0f) each(on[j], by[j]);
        }
    }
}
