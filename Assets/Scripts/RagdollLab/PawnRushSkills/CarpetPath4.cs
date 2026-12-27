using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1208 (the user, 12-27: "계단 경사 방향 그대로 갔으면 좋겠고 ... 바닥이 경사로면 그 바닥 경사 결 대로 이어지게"): the way the
    /// queen's 행차 carpet lies. It went out level from her feet, up into a stair or out over one; now it follows the floor:
    /// a ramp as it is, a stair as one slope over the edges of its steps. The rules (RagdollPawn.SetFourC.cs: whom its front
    /// reaches; RagdollPawn.FunQueenRook.cs: the roll back) and the picture (PawnRushSkillFx.SetFourC.cs, the warning arrow)
    /// all read this one path, each PC working it out from the same start, way and length on its own copy of the course.
    ///
    /// Distances are metres over the ground (as the carpet's length and speed always were), heights the world's. On a level
    /// floor the path is one level piece at the start's height: everything there is as it was. A floor that drops away by
    /// more than <see cref="Down"/> (a pit, the edge of a balcony) is a gap: the carpet goes on level over it, as it did, and
    /// takes the floor up again where there is one.
    /// </summary>
    public sealed class CarpetPath4
    {
        /// <summary>A steep face this high over the floor is a wall in its way (the height it was always looked for at).</summary>
        public const float Up = 0.5f;
        const float Down = 1.5f, Step = 0.125f, Bridge = 1.3f, Same = 0.006f, Row = 0.375f;

        /// <summary>A wall ahead: from <paramref name="at"/> along <paramref name="dir"/> within <paramref name="far"/>, how
        /// far it is. Null: nothing stops it (a screen, told the length the host found).</summary>
        public delegate bool Wall(Vector3 at, Vector3 dir, float far, out float metres);

        public readonly Vector3 From, Dir, Side;
        /// <summary>How far it rolls (m over the ground): what was asked, or up to the wall in its way.</summary>
        public readonly float Length;
        // Its cloth, a grid: how far along each row is, and in each row the heights of its columns from left to right, evenly
        // over its width (one column: the middle alone, for a look that needs no width).
        readonly float[] xs, hs;
        readonly int cols;
        readonly float half;
        /// <summary>One level piece: a flat floor.</summary>
        public readonly bool Level;

        static readonly RaycastHit[] rays = new RaycastHit[32];
        static CarpetPath4 last;
        static float lastWidth, lastAt = -1f;

        /// <summary>The path of a carpet of <paramref name="length"/> x <paramref name="width"/> m from
        /// <paramref name="from"/> (on the floor) along the flat way <paramref name="dir"/>.</summary>
        public static CarpetPath4 Lay(Vector3 from, Vector3 dir, float length, float width, Wall wall = null)
        {
            // (The host's screen asks for the one its rules have just laid.)
            if (wall == null && last != null && Mathf.Abs(Time.time - lastAt) < 0.5f && Mathf.Abs(last.Length - length) < 1e-3f
                && Mathf.Abs(lastWidth - width) < 1e-3f && (last.From - from).sqrMagnitude < 1e-6f && Vector3.Dot(last.Dir, dir) > 0.99999f)
                return last;
            last = new CarpetPath4(from, dir, length, width, wall);
            lastWidth = width;
            lastAt = Time.time;
            return last;
        }

        /// <summary>The way down its middle alone, not kept: for a look at one height on it each frame (the warning).</summary>
        public static CarpetPath4 Middle(Vector3 from, Vector3 dir, float length) => new CarpetPath4(from, dir, length, 0f, null);

        CarpetPath4(Vector3 from, Vector3 dir, float length, float width, Wall wall)
        {
            dir.y = 0f;
            Dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.forward;
            Side = Vector3.Cross(Vector3.up, Dir);
            half = width * 0.5f;
            length = Mathf.Max(0.05f, length);
            float h = Floor(from, from.y, Up, Down, out float start) ? start : from.y, at = 0f;
            From = new Vector3(from.x, h, from.z);
            float h0 = h;

            // Down its middle: from floor to floor, up to the first wall.
            var x = new List<float>(180) { 0f };
            var y = new List<float>(180) { h };
            while (at < length - 1e-4f)
            {
                float step = Mathf.Min(Step, length - at);
                if (wall != null && wall(Spot(at, h + Up), Dir, step, out float met))
                {
                    length = Mathf.Max(0.5f, at + met - 0.3f);
                    break;
                }
                float next = at + step, was = h;
                float nh = Floor(Spot(next, h), h, Up, Down, out float got) ? got : h;   // (a gap: level over it)
                Edge(x, y, at, h, next, nh, c => Floor(Spot(c, was), was, Up, Down, out float g) ? g : was);
                at = next;
                h = nh;
            }
            Length = length;
            // (A wall met: what was looked at past the end goes; the end itself is on the last floor found.)
            while (x.Count > 1 && x[x.Count - 1] > length) { x.RemoveAt(x.Count - 1); y.RemoveAt(y.Count - 1); }
            if (x[x.Count - 1] < length - 1e-3f) { x.Add(length); y.Add(y[y.Count - 1]); }
            float[] middle = Stretch(x, y);

            // To its sides, row by row outwards, each following the floor beside the one before it.
            int n = x.Count, side = width > 0.1f ? Mathf.Max(1, Mathf.CeilToInt(half / Row)) : 0;
            cols = side * 2 + 1;
            var grid = new float[n * cols];
            for (int i = 0; i < n; i++) grid[i * cols + side] = middle[i];
            for (int sign = -1; sign <= 1 && side > 0; sign += 2)
                for (int c = 1; c <= side; c++)
                    Beside(x, grid, side + sign * c, side + sign * (c - 1));
            // What still stands up between two of them (a stair's edge running along the carpet) lifts them both.
            for (int i = 0; i < n && side > 0; i++)
            {
                if (LevelRow(grid, i)) continue;
                for (int c = 0; c < cols - 1; c++)
                {
                    int k = i * cols + c;
                    float mid = (grid[k] + grid[k + 1]) * 0.5f;
                    if (!Floor(Spot(x[i], mid) + Side * Across(c + 0.5f), mid, 0.4f, 0f, out float found) || found < mid + 0.01f) continue;
                    grid[k] += found - mid;
                    grid[k + 1] += found - mid;
                }
            }

            // Only the rows where it bends (and one every two metres: looking back further than that costs more than it saves);
            // a level floor is its two ends.
            bool level = true;
            foreach (float v in grid) level &= Mathf.Abs(v - h0) < Same;
            var keep = new List<int> { 0 };
            int last0 = 0;
            for (int i = 2; i < n && !level; i++)
            {
                bool straight = i - last0 <= 16;
                for (int k = last0 + 1; k < i && straight; k++)
                {
                    float t = (x[k] - x[last0]) / Mathf.Max(1e-5f, x[i] - x[last0]);
                    for (int c = 0; c < cols && straight; c++)
                        straight = Mathf.Abs(Mathf.Lerp(grid[last0 * cols + c], grid[i * cols + c], t) - grid[k * cols + c]) < Same;
                }
                if (straight) continue;
                last0 = i - 1;
                keep.Add(last0);
            }
            if (n > 1) keep.Add(n - 1);
            xs = new float[keep.Count];
            hs = new float[keep.Count * cols];
            Level = true;
            for (int i = 0; i < keep.Count; i++)
            {
                xs[i] = x[keep[i]];
                for (int c = 0; c < cols; c++)
                {
                    float v = hs[i * cols + c] = grid[keep[i] * cols + c];
                    if (Mathf.Abs(v - From.y) > 0.02f) Level = false;
                }
            }
        }

        Vector3 Spot(float along, float height) => new Vector3(From.x + Dir.x * along, height, From.z + Dir.z * along);

        /// <summary>How far to the right of its middle a column is.</summary>
        float Across(float column) => cols < 2 ? 0f : (column / (cols - 1) * 2f - 1f) * half;

        bool LevelRow(float[] grid, int row)
        {
            for (int c = 1; c < cols; c++)
                if (Mathf.Abs(grid[row * cols + c] - grid[row * cols]) > 0.01f) return false;
            return true;
        }

        /// <summary>Adds the next point of a way, and before it a step's two corners where there is one between: found to a
        /// centimetre, so no corner of a stair stands through the cloth.</summary>
        static void Edge(List<float> x, List<float> y, float at, float h, float next, float nh, System.Func<float, float> floor)
        {
            if (Mathf.Abs(nh - h) > (next - at) * 1.2f)
            {
                float a = at, b = next, mid = (h + nh) * 0.5f;
                for (int i = 0; i < 4; i++)
                {
                    float c = (a + b) * 0.5f;
                    if (floor(c) > mid == h > mid) a = c;
                    else b = c;
                }
                if (a > at + 1e-3f) { x.Add(a); y.Add(h); }
                if (b < next - 1e-3f) { x.Add(b); y.Add(nh); }
            }
            x.Add(next);
            y.Add(nh);
        }

        /// <summary>One column beside another already laid (<paramref name="inner"/>, nearer the middle): the floor under it
        /// where that is the same floor going on - a rail, a wall's foot or a drop beside the carpet leaves it level there.</summary>
        void Beside(List<float> x, float[] grid, int column, int inner)
        {
            int n = x.Count;
            float across = Across(column);
            var px = new List<float>(n + 40);
            var py = new List<float>(n + 40);
            float h = 0f;
            for (int i = 0; i < n; i++)
            {
                float beside = grid[i * cols + inner];
                // (Going on just as the one beside it: only every third row is looked at. A ray costs, and there are many.)
                if (i > 0 && i + 2 < n && Mathf.Abs(h - grid[(i - 1) * cols + inner]) < 0.01f)
                {
                    float ahead = grid[(i + 2) * cols + inner];
                    if (Mathf.Abs(Under(x[i + 2], ahead) - ahead) < 0.01f)
                    {
                        for (int k = i; k < i + 3; k++) { px.Add(x[k]); py.Add(grid[k * cols + inner]); }
                        h = ahead;
                        i += 2;
                        continue;
                    }
                }
                float nh = Under(x[i], beside);
                if (i == 0) { px.Add(x[0]); py.Add(nh); }
                else Edge(px, py, x[i - 1], h, x[i], nh, c => Under(c, beside));
                h = nh;
            }
            var over = Stretch(px, py);
            for (int i = 0, k = 0; i < n; i++)
            {
                while (k < px.Count - 1 && px[k] < x[i] - 1e-5f) k++;
                grid[i * cols + column] = over[k];
            }

            float Under(float along, float beside) =>
                Floor(Spot(along, beside) + Side * across, beside, 0.45f, 0.6f, out float found) ? found : beside;
        }

        /// <summary>The cloth is stretched over what sticks up: between any two points at most <see cref="Bridge"/> apart it is
        /// no lower than the straight line between them (a stair's edges joined into one slope).</summary>
        static float[] Stretch(List<float> x, List<float> y)
        {
            int n = x.Count;
            var h = y.ToArray();
            for (int i = 0; i < n; i++)
                for (int j = i + 2; j < n && x[j] - x[i] <= Bridge; j++)
                {
                    float w = x[j] - x[i];
                    if (w < 1e-4f) continue;
                    for (int k = i + 1; k < j; k++)
                        h[k] = Mathf.Max(h[k], Mathf.Lerp(y[i], y[j], (x[k] - x[i]) / w));
                }
            return h;
        }

        /// <summary>The floor at <paramref name="at"/>, from <paramref name="up"/> over <paramref name="height"/> to
        /// <paramref name="down"/> under it: not a
        /// piece, a loose body or a rook's wall (it runs under its own team's, and the rules stop it at the other's).</summary>
        static bool Floor(Vector3 at, float height, float up, float down, out float found)
        {
            found = height;
            float top = height + up + 0.05f, best = float.MaxValue;
            int n = Physics.RaycastNonAlloc(new Vector3(at.x, top, at.z), Vector3.down, rays, up + 0.05f + down, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = rays[i].collider;
                if (rays[i].distance >= best || RagdollPawn.ColliderOwner.ContainsKey(c)) continue;
                var body = c.attachedRigidbody;
                if (body != null && !body.isKinematic) continue;
                if (PawnRushKitWall.All.Count > 0 && c.GetComponentInParent<PawnRushKitWall>() != null) continue;
                best = rays[i].distance;
            }
            if (best == float.MaxValue) return false;
            found = top - best;
            return true;
        }

        // ---------------------------------------------------------------- reading it

        /// <summary>The rows it bends at (its two ends among them), and its columns from left to right.</summary>
        public int Rows => xs.Length;
        public int Columns => cols;
        public float RowAt(int i) => xs[i];
        public float ColumnAt(int c) => Across(c);

        /// <summary>The cloth's height <paramref name="along"/> it, <paramref name="across"/> to its right (held at its ends and
        /// sides).</summary>
        public float Height(float along, float across = 0f)
        {
            along = Mathf.Clamp(along, 0f, Length);
            int i = 0, c = 0;
            while (i < xs.Length - 2 && xs[i + 1] <= along) i++;
            int j = Mathf.Min(i + 1, xs.Length - 1);
            float t = j == i ? 0f : Mathf.Clamp01((along - xs[i]) / Mathf.Max(1e-4f, xs[j] - xs[i])), u = 0f;
            if (cols > 1)
            {
                float at = Mathf.Clamp01((across / half + 1f) * 0.5f) * (cols - 1);
                c = Mathf.Min((int)at, cols - 2);
                u = at - c;
            }
            int d = Mathf.Min(c + 1, cols - 1);
            return Mathf.Lerp(Mathf.Lerp(hs[i * cols + c], hs[i * cols + d], u), Mathf.Lerp(hs[j * cols + c], hs[j * cols + d], u), t);
        }

        /// <summary>Its height under a place, and where that is on it (how far along, how far to the right).</summary>
        public float HeightUnder(Vector3 p, out float along, out float across)
        {
            Vector3 d = new Vector3(p.x - From.x, 0f, p.z - From.z);
            along = Vector3.Dot(d, Dir);
            across = Vector3.Dot(d, Side);
            return Height(along, across);
        }

        /// <summary>A point of the cloth.</summary>
        public Vector3 Point(float along, float across = 0f) =>
            Spot(along, Height(along, across)) + Side * across;

        /// <summary>How steep it is there along its way (m up per m on; averaged over <paramref name="reach"/> m either side).</summary>
        public float Slope(float along, float reach = 0.3f)
        {
            float a = Mathf.Clamp(along - reach, 0f, Length), b = Mathf.Clamp(along + reach, 0f, Length);
            return b - a < 1e-3f ? 0f : (Height(b) - Height(a)) / (b - a);
        }

        /// <summary>Lays something flat <paramref name="long4"/> m long on it there: its middle (raised so the cloth stands
        /// through it nowhere), the way it lies and its up.</summary>
        public Vector3 Rest(float along, float long4, out Vector3 way, out Vector3 up)
        {
            float half = long4 * 0.5f, a = Mathf.Clamp(along - half, 0f, Length), b = Mathf.Clamp(along + half, 0f, Length);
            float wide = Mathf.Min(0.75f, half), h = Height(along);
            float lean = wide < 0.1f ? 0f : (Height(along, wide) - Height(along, -wide)) / (2f * wide);
            float slope = b - a < 1e-3f ? 0f : (Height(b) - Height(a)) / (b - a);
            way = (Dir + Vector3.up * slope).normalized;
            up = Vector3.Cross(way, (Side + Vector3.up * lean).normalized).normalized;
            return Spot(along, Mathf.Max(h, (Height(a) + Height(b)) * 0.5f, (Height(along, wide) + Height(along, -wide)) * 0.5f));
        }
    }
}
