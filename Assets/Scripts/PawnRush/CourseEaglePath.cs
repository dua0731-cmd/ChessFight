using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1131 (12-22, the user: "멈추지 않고 쭉 자연스럽게 날아가는거야 ... 독수리가 뚝뚝 끊기는 느낌이 들면 안 돼"): a course
    // eagle's line as it flies it - the planner's corners turned into one smooth curve (centripetal Catmull-Rom through
    // them, so it neither loops nor overshoots), cut into short even steps; where along it a point is, which way it runs
    // there (over a couple of metres, so the heading never jumps from one step to the next), and the nearest step to a
    // place.
    public sealed class CourseEaglePath
    {
        public readonly List<Vector3> P = new List<Vector3>();
        public float[] S = new float[0];
        public float Length;

        public const float Step = .5f;

        public static CourseEaglePath Smooth(IList<Vector3> knots, float step = Step)
        {
            var path = new CourseEaglePath();
            var k = new List<Vector3>();
            foreach (var p in knots)
                if (k.Count == 0 || (p - k[k.Count - 1]).sqrMagnitude > .04f) k.Add(p);
            if (k.Count == 0) { path.Measure(); return path; }
            if (k.Count == 1) { path.P.Add(k[0]); path.Measure(); return path; }
            for (int i = 0; i < k.Count - 1; i++)
            {
                Vector3 p1 = k[i], p2 = k[i + 1];
                Vector3 p0 = i > 0 ? k[i - 1] : p1 + (p1 - p2);
                Vector3 p3 = i + 2 < k.Count ? k[i + 2] : p2 + (p2 - p1);
                int n = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(p1, p2) / step));
                for (int j = 0; j < n; j++) path.P.Add(Centripetal(p0, p1, p2, p3, j / (float)n));
            }
            path.P.Add(k[k.Count - 1]);
            path.Measure();
            return path;
        }

        static Vector3 Centripetal(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float u)
        {
            float t0 = 0f;
            float t1 = t0 + Mathf.Max(1e-3f, Mathf.Sqrt(Vector3.Distance(p0, p1)));
            float t2 = t1 + Mathf.Max(1e-3f, Mathf.Sqrt(Vector3.Distance(p1, p2)));
            float t3 = t2 + Mathf.Max(1e-3f, Mathf.Sqrt(Vector3.Distance(p2, p3)));
            float t = Mathf.Lerp(t1, t2, u);
            Vector3 a1 = (t1 - t) / (t1 - t0) * p0 + (t - t0) / (t1 - t0) * p1;
            Vector3 a2 = (t2 - t) / (t2 - t1) * p1 + (t - t1) / (t2 - t1) * p2;
            Vector3 a3 = (t3 - t) / (t3 - t2) * p2 + (t - t2) / (t3 - t2) * p3;
            Vector3 b1 = (t2 - t) / (t2 - t0) * a1 + (t - t0) / (t2 - t0) * a2;
            Vector3 b2 = (t3 - t) / (t3 - t1) * a2 + (t - t1) / (t3 - t1) * a3;
            return (t2 - t) / (t2 - t1) * b1 + (t - t1) / (t2 - t1) * b2;
        }

        void Measure()
        {
            S = new float[P.Count];
            for (int i = 1; i < P.Count; i++) S[i] = S[i - 1] + Vector3.Distance(P[i - 1], P[i]);
            Length = P.Count > 0 ? S[P.Count - 1] : 0f;
        }

        public Vector3 At(float s)
        {
            int n = P.Count;
            if (n == 0) return Vector3.zero;
            if (n == 1 || s <= 0f) return P[0];
            if (s >= Length) return P[n - 1];
            int lo = 0, hi = n - 1;
            while (hi - lo > 1) { int mid = (lo + hi) / 2; if (S[mid] <= s) lo = mid; else hi = mid; }
            float span = Mathf.Max(1e-5f, S[hi] - S[lo]);
            return Vector3.Lerp(P[lo], P[hi], (s - S[lo]) / span);
        }

        /// <summary>Which way the line runs at s, over a metre and a half each side.</summary>
        public Vector3 Dir(float s)
        {
            Vector3 d = At(Mathf.Min(Length, s + 1.5f)) - At(Mathf.Max(0f, s - 1.5f));
            return d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.forward;
        }

        /// <summary>The step nearest a place (between from and to along the line): metres along, and how far off.</summary>
        public float Nearest(Vector3 p, out float distance, float from = 0f, float to = float.MaxValue)
        {
            float best = float.MaxValue, at = 0f;
            for (int i = 0; i < P.Count; i++)
            {
                if (S[i] < from || S[i] > to) continue;
                float d = (P[i] - p).sqrMagnitude;
                if (d < best) { best = d; at = S[i]; }
            }
            distance = best < float.MaxValue ? Mathf.Sqrt(best) : float.MaxValue;
            return at;
        }
    }

    // How fast an eagle goes along a line (CourseEaglePath): up to its speed as quickly as it may, slower round a bend
    // (no more than `lateral` m/s² across the way), from v0 at the start to v1 at the end; then when it is where.
    public sealed class CourseEagleRun
    {
        public CourseEaglePath Path;
        public float[] V = new float[0], T = new float[0];
        public float Total;

        public static CourseEagleRun Plan(CourseEaglePath path, float v0, float v1, float top, float accel, float lateral)
        {
            var run = new CourseEagleRun { Path = path };
            int n = path.P.Count;
            run.V = new float[n];
            run.T = new float[n];
            if (n < 2) return run;
            var limit = new float[n];
            for (int i = 0; i < n; i++)
            {
                limit[i] = top;
                int a = Mathf.Max(0, i - 4), b = Mathf.Min(n - 1, i + 4);
                if (a == i || b == i) continue;
                Vector3 d0 = path.P[i] - path.P[a], d1 = path.P[b] - path.P[i];
                float ang = Vector3.Angle(d0, d1) * Mathf.Deg2Rad;
                if (ang < 1e-3f) continue;
                float radius = (d0.magnitude + d1.magnitude) * .5f / ang;
                limit[i] = Mathf.Min(top, Mathf.Max(1.5f, Mathf.Sqrt(lateral * radius)));
            }
            run.V[0] = Mathf.Min(v0, limit[0]);
            for (int i = 1; i < n; i++)
            {
                float ds = path.S[i] - path.S[i - 1];
                run.V[i] = Mathf.Min(limit[i], Mathf.Sqrt(run.V[i - 1] * run.V[i - 1] + 2f * accel * ds));
            }
            run.V[n - 1] = Mathf.Min(run.V[n - 1], v1);
            for (int i = n - 2; i >= 0; i--)
            {
                float ds = path.S[i + 1] - path.S[i];
                run.V[i] = Mathf.Min(run.V[i], Mathf.Sqrt(run.V[i + 1] * run.V[i + 1] + 2f * accel * ds));
            }
            for (int i = 1; i < n; i++)
            {
                float ds = path.S[i] - path.S[i - 1];
                run.T[i] = run.T[i - 1] + ds / Mathf.Max(.05f, (run.V[i - 1] + run.V[i]) * .5f);
            }
            run.Total = run.T[n - 1];
            return run;
        }

        /// <summary>(For the log and the check) where the planned speed drops under `under` m/s more than `after` seconds
        /// from the start and `before` seconds from the end: the slowest point of each such place (3 m apart at least), as
        /// indices into Path.P.</summary>
        public List<int> SlowSpots(float under, float after, float before)
        {
            var spots = new List<int>();
            int n = V.Length;
            for (int i = 1; i < n - 1; i++)
            {
                if (V[i] >= under || V[i] > V[i - 1] || V[i] > V[i + 1]) continue;
                if (T[i] <= after || T[i] >= Total - before) continue;
                int last = spots.Count - 1;
                if (last >= 0 && Path.S[i] - Path.S[spots[last]] < 3f)
                {
                    if (V[i] < V[spots[last]]) spots[last] = i;
                    continue;
                }
                spots.Add(i);
            }
            return spots;
        }

        /// <summary>Metres along the line `t` seconds in, and the speed then.</summary>
        public float SAt(float t, out float v)
        {
            int n = T.Length;
            v = 0f;
            if (n < 2) return 0f;
            if (t <= 0f) { v = V[0]; return 0f; }
            if (t >= Total) { v = V[n - 1]; return Path.Length; }
            int lo = 0, hi = n - 1;
            while (hi - lo > 1) { int mid = (lo + hi) / 2; if (T[mid] <= t) lo = mid; else hi = mid; }
            float span = Mathf.Max(1e-5f, T[hi] - T[lo]), x = (t - T[lo]) / span;
            v = Mathf.Lerp(V[lo], V[hi], x);
            // Within a step the speed changes evenly: the distance is the speed's average over it.
            float ds = Path.S[hi] - Path.S[lo];
            float vl = V[lo], vh = V[hi];
            float along = (vl * x + .5f * (vh - vl) * x * x) * span;
            return Mathf.Min(Path.S[lo] + Mathf.Min(ds, along), Path.Length);
        }
    }
}
