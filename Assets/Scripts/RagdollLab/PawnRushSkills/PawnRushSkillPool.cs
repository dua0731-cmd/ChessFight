using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1227 (the user 2026-12-29: "성수병도 마찬가지로 기울기에 따라서 해줘"): where the holy water is DRAWN. It was one level sheet
    /// at the height of its middle: on a ramp one side hung in the air, the other ran into the slope. Now the floor under it
    /// is measured once as the bottle breaks, by every PC for itself (nothing more is sent), and the sheet lies along it: as
    /// wide as before seen from above, up and down a ramp, over steps, ending at a ledge. On a flat floor, level or tilted,
    /// it is one plane; elsewhere a grid.
    /// The picture only: who slips in it is the host's old rule (RagdollPawn.SetFour.cs: the radius, and no more than 0.6 m
    /// above or below its middle), left as it was on the user's word ("판정은 안고쳐도 돼", 2026-12-29).
    /// </summary>
    public sealed class PawnRushSkillPool
    {
        const float Cell = 0.125f;
        /// <summary>The most the floor may step between two cells for the water to run on (m).</summary>
        const float Riser = 0.35f;
        /// <summary>How far past its radius the wandering edge and the light round it reach.</summary>
        const float Margin = 1.25f;

        public Vector3 At { get; private set; }
        public float Radius { get; private set; }
        /// <summary>One plane: on it the height is At.y + tilt.x * x + tilt.y * z.</summary>
        public bool Flat { get; private set; }
        Vector2 tilt;
        int half, side;
        float[] high;    // the floor in each cell (NaN: no water runs there)
        float[] shore;   // metres to where the floor ends (at its edge 0; large: far from any)

        PawnRushSkillPool() { }

        public static PawnRushSkillPool Lay(RagdollPawn by, Vector3 at, float radius)
        {
            var pool = new PawnRushSkillPool { At = at, Radius = radius, Flat = true };
            if (by != null && by.WallFloor(at + Vector3.up * 0.4f, 1f, out float middle))
            {
                pool.At = new Vector3(at.x, middle, at.z);
                if (!pool.OnePlane(by)) pool.Measure(by);
            }
            return pool;
        }

        /// <summary>Feet at <paramref name="feet"/> are in the water: within its radius seen from above, and no more than
        /// <paramref name="off"/> over or under the floor it lies on there. (For the splashes round them, not for the rules.)</summary>
        public bool Holds(Vector3 feet, float off)
        {
            float x = feet.x - At.x, z = feet.z - At.z;
            return x * x + z * z <= Radius * Radius && Floor(x, z, out float y) && Mathf.Abs(feet.y - y) <= off;
        }

        bool Floor(float x, float z, out float y)
        {
            y = At.y + tilt.x * x + tilt.y * z;
            if (Flat) return true;
            int i = Mathf.RoundToInt(x / Cell) + half, j = Mathf.RoundToInt(z / Cell) + half;
            if (i < 0 || j < 0 || i >= side || j >= side) return false;
            y = high[j * side + i];
            return !float.IsNaN(y);
        }

        // ---------------------------------------------------------------- the floor

        /// <summary>Twelve spokes out from the middle: every point of them there and on one plane (3 cm)?</summary>
        bool OnePlane(RagdollPawn by)
        {
            const int spokes = 12;
            float reach = Radius * Margin;
            int along = Mathf.Max(2, Mathf.CeilToInt(reach / 0.4f));
            var found = new List<Vector3>(spokes * along);
            for (int s = 0; s < spokes; s++)
            {
                float a = s * Mathf.PI * 2f / spokes, y = At.y;
                for (int k = 1; k <= along; k++)
                {
                    float r = reach * k / along, x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                    if (!by.WallFloor(new Vector3(At.x + x, y + 0.6f, At.z + z), 1.2f, out y)) return false;
                    found.Add(new Vector3(x, y - At.y, z));
                }
            }
            // (the points lie evenly all round: the least squares' cross terms are nothing)
            float xx = 0f, zz = 0f, xy = 0f, zy = 0f;
            foreach (var p in found)
            {
                xx += p.x * p.x;
                zz += p.z * p.z;
                xy += p.x * p.y;
                zy += p.z * p.y;
            }
            var t = new Vector2(xy / Mathf.Max(1e-4f, xx), zy / Mathf.Max(1e-4f, zz));
            foreach (var p in found)
                if (Mathf.Abs(p.y - t.x * p.x - t.y * p.z) > 0.03f) return false;
            tilt = t.sqrMagnitude < 1e-5f ? Vector2.zero : t;
            return true;
        }

        /// <summary>From the middle outward, cell by cell, as far as the water would run.</summary>
        void Measure(RagdollPawn by)
        {
            Flat = false;
            half = Mathf.CeilToInt(Radius * Margin / Cell) + 1;
            side = half * 2 + 1;
            high = new float[side * side];
            shore = new float[side * side];
            for (int i = 0; i < high.Length; i++) high[i] = float.NaN;
            var next = new Queue<int>();
            int middle = half * side + half;
            high[middle] = At.y;
            next.Enqueue(middle);
            while (next.Count > 0)
            {
                int c = next.Dequeue();
                for (int k = 0; k < 4; k++)
                {
                    int i = c % side + (k == 0 ? 1 : k == 1 ? -1 : 0), j = c / side + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    if (i < 0 || j < 0 || i >= side || j >= side) continue;
                    int n = j * side + i;
                    if (!float.IsNaN(high[n])) continue;
                    if (!by.WallFloor(new Vector3(At.x + (i - half) * Cell, high[c] + Riser, At.z + (j - half) * Cell), Riser * 2f, out float y)) continue;
                    high[n] = y;
                    next.Enqueue(n);
                }
            }
            // How far each cell is from where the floor ends (two sweeps; the grid's own rim is no end).
            const float far = 9f;
            for (int i = 0; i < shore.Length; i++) shore[i] = float.IsNaN(high[i]) ? 0f : far;
            for (int sweep = 0; sweep < 2; sweep++)
                for (int m = 0; m < shore.Length; m++)
                {
                    int n = sweep == 0 ? m : shore.Length - 1 - m, d = sweep == 0 ? -1 : 1, i = n % side, j = n / side;
                    Nearer(n, i + d, j, 1f);
                    Nearer(n, i, j + d, 1f);
                    Nearer(n, i + d, j + d, 1.4142f);
                    Nearer(n, i - d, j + d, 1.4142f);
                }
            for (int i = 0; i < shore.Length; i++) shore[i] -= Cell * 0.5f;
        }

        void Nearer(int n, int i, int j, float cells)
        {
            if (i >= 0 && j >= 0 && i < side && j < side) shore[n] = Mathf.Min(shore[n], shore[j * side + i] + cells * Cell);
        }

        // ---------------------------------------------------------------- its picture

        /// <summary>The sheet the water is drawn on, from <see cref="At"/>, <paramref name="lift"/> over the floor. Its u and v run
        /// along the world's x and z, 0 to 1 over <paramref name="size"/> metres; the third is the metres to the floor's end.</summary>
        public Mesh Sheet(float size, float lift)
        {
            var at = new List<Vector3>();
            var uv = new List<Vector3>();
            var tris = new List<int>();
            var mesh = new Mesh { name = "Holy water sheet", hideFlags = HideFlags.HideAndDontSave };
            void Put(float x, float y, float z, float end)
            {
                at.Add(new Vector3(x, y + lift, z));
                uv.Add(new Vector3(x / size + 0.5f, z / size + 0.5f, end));
            }
            if (Flat)
            {
                float h = size * 0.5f;
                for (int k = 0; k < 4; k++)
                {
                    float x = (k & 1) == 0 ? -h : h, z = k < 2 ? -h : h;
                    Put(x, tilt.x * x + tilt.y * z, z, 9f);
                }
                tris.AddRange(new[] { 0, 2, 1, 1, 2, 3 });
            }
            else
            {
                for (int n = 0; n < high.Length; n++)
                {
                    int i = n % side, j = n / side;
                    Put((i - half) * Cell, Over(i, j) - At.y, (j - half) * Cell, shore[n]);
                }
                for (int j = 0; j + 1 < side; j++)
                    for (int i = 0; i + 1 < side; i++)
                    {
                        int a = j * side + i, b = a + 1, c = a + side, d = c + 1;
                        if (float.IsNaN(high[a]) && float.IsNaN(high[b]) && float.IsNaN(high[c]) && float.IsNaN(high[d])) continue;
                        tris.AddRange(new[] { a, c, b, b, c, d });
                    }
            }
            mesh.SetVertices(at);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>The sheet's height at a cell: its floor's, a step's upper floor right under its edge (or the sheet cuts into
        /// the step), and past the floor's end that of the floor beside it.</summary>
        float Over(int i, int j)
        {
            float own = High(i, j);
            if (float.IsNaN(own))
            {
                float sum = 0f;
                int n = 0;
                for (int y = -1; y <= 1; y++)
                    for (int x = -1; x <= 1; x++)
                    {
                        float h = High(i + x, j + y);
                        if (float.IsNaN(h)) continue;
                        sum += h;
                        n++;
                    }
                return n > 0 ? sum / n : At.y;
            }
            float top = own;
            for (int k = 0; k < 4; k++)
            {
                int x = k == 0 ? 1 : k == 1 ? -1 : 0, y = k == 2 ? 1 : k == 3 ? -1 : 0;
                float up = High(i + x, j + y) - own, back = own - High(i - x, j - y);
                if (up > 0.06f && !(back > up * 0.5f)) top = Mathf.Max(top, own + up);   // (a slope rises on both sides of it)
            }
            return top;
        }

        float High(int i, int j) => i < 0 || j < 0 || i >= side || j >= side ? float.NaN : high[j * side + i];
    }
}
