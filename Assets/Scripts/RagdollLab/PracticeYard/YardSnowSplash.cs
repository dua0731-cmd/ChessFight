using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The shape a snowball leaves on what it hit (R1159 ②, YardSnow.Marks.cs; user 12-25: "눈에 맞은 부분이 플랫해가지고 캐릭터
    /// 머리처럼 둥근 부분에 맞으면은 뚫고 가더라고"): not one flat clump set on it, but a piece of the very surface it lies on,
    /// raised into a lump that is thick in the middle and goes in under the surface at its ragged edge. On a body that piece is
    /// cut out of the drawn skin and hangs on the same bones, so it bends with a head, an arm or a rook's battlements; on the map
    /// the surface is felt for point by point.
    ///   Only the geometry is here, with no scene in it.
    /// </summary>
    static class YardSnowSplash
    {
        /// <summary>A drawn body's mesh as it is read once: its points, what they hang on, its triangles.</summary>
        public sealed class Skin
        {
            public Vector3[] points;
            public int[] triangles;
            public BoneWeight[] weights;
            public Matrix4x4[] binds;
        }

        /// <summary>What comes out: points in the space the mesh is to have, how far each goes to lie under the surface (the
        /// snow melted away), the bones they hang on (none on the map) and the triangles.</summary>
        public sealed class Patch
        {
            public readonly List<Vector3> points = new List<Vector3>(), sunk = new List<Vector3>();
            public readonly List<BoneWeight> weights = new List<BoneWeight>();
            public readonly List<int> triangles = new List<int>();

            public void Clear()
            {
                points.Clear();
                sunk.Clear();
                weights.Clear();
                triangles.Clear();
            }
        }

        /// <summary>Feels for the map: from a point along a way, so far; where it is met and which way it faces there.</summary>
        public delegate bool Feel(Vector3 from, Vector3 way, float far, out Vector3 at, out Vector3 normal);

        // How fine the piece cut out of a skin is (m), how far under the surface its edge goes and the melted snow lies, and the
        // steepest a face may look away from the middle's and still be part of it (a cosine).
        const float Fine = 0.016f, Under = 0.006f, Melted = 0.009f, Aside = 0.08f;
        // The crumbs of it that stick round the lump: how many at most, and how far out the farthest lies (in radii).
        const int Crumbs = 4;
        const float Spread = 1.6f;

        static Vector3[] world = new Vector3[0];
        static readonly List<Vector3> at = new List<Vector3>(), lift = new List<Vector3>(), soft = new List<Vector3>();
        static readonly List<float> rise = new List<float>();
        static readonly List<BoneWeight> hold = new List<BoneWeight>();
        static List<int> faces = new List<int>(), next = new List<int>();
        static readonly Dictionary<Vector3Int, int> spots = new Dictionary<Vector3Int, int>();
        static readonly Dictionary<long, int> halves = new Dictionary<long, int>();
        static readonly Dictionary<int, int> kept = new Dictionary<int, int>();

        // The outline round the middle: about one, with a few blunt fingers, another for every seed.
        static float Reach(float angle, int seed) =>
            0.9f + 0.09f * Mathf.Sin(3f * angle + seed * 1.7f) + 0.075f * Mathf.Sin(5f * angle + seed * 2.9f) + 0.05f * Mathf.Sin(8f * angle + seed * 4.3f);

        // How high the snow stands over the surface, `share` of the way from its middle to its edge.
        static float Rise(float share, float high)
        {
            float dome = share < 1f ? Mathf.Pow(1f - share * share, 0.62f) : 0f;
            return high * dome - Under * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.72f, 1f, share));
        }

        // The same with the crumbs round it: x and y from the middle, in radii; far: the whole way there.
        static float Height(float x, float y, float far, float high, int seed)
        {
            float bump = Mathf.PerlinNoise(x * 2.7f + seed * 3.1f + 40f, y * 2.7f + 60f) - 0.5f;
            float rise = Rise(far / Reach(Mathf.Atan2(y, x), seed), high * (1f + 0.55f * bump));
            if (far < 0.8f) return rise;
            for (int i = 0; i < Crumbs; i++)
            {
                float angle = 2f * Mathf.PI * (i + 0.35f * Mathf.Sin(seed * 5.1f + i * 2.3f)) / Crumbs + seed * 2.1f, away = 1.22f + 0.12f * Mathf.Sin(seed * 3.7f + i * 4.1f);
                float size = 0.2f + 0.06f * Mathf.Sin(seed * 1.3f + i * 7.7f), dx = x - away * Mathf.Cos(angle), dy = y - away * Mathf.Sin(angle);
                float off = Mathf.Sqrt(dx * dx + dy * dy + Mathf.Max(0f, far * far - x * x - y * y) * 0.25f) / size;
                if (off < 1f) rise = Mathf.Max(rise, Rise(off, high * size * 2.2f));
            }
            return rise;
        }

        // ------------------------------------------------------------------ on a drawn body

        /// <summary>The piece of a skin round the place a ball going `way` meets it, near `near`. bones: each bone's transform
        /// now; most: how many bones a point is drawn with; radius and high: of the lump (m). false: there is no skin there.</summary>
        public static bool OnSkin(Skin skin, Matrix4x4[] bones, int most, Vector3 near, Vector3 way, float radius, float high, int seed, Patch into)
        {
            into.Clear();
            int n = skin.points.Length;
            if (n == 0 || skin.weights.Length != n || bones.Length < skin.binds.Length) return false;
            way = way.sqrMagnitude > 1e-6f ? way.normalized : Vector3.down;
            var turn = Turns(skin, bones);
            if (world.Length < n) world = new Vector3[n];
            for (int i = 0; i < n; i++) world[i] = Blend(turn, skin.weights[i], most).MultiplyPoint3x4(skin.points[i]);
            if (!Middle(skin.triangles, near, way, out Vector3 middle, out Vector3 normal)) return false;
            Cut(skin, middle, normal, radius);
            if (faces.Count == 0) return false;
            Refine(middle, radius);
            Normals();
            Shape(middle, normal, radius, high, seed);
            // Back into the space of the mesh, through what each point hangs on.
            kept.Clear();
            for (int f = 0; f < faces.Count; f++)
            {
                // Three points under the surface: nobody ever sees it.
                if (f % 3 == 0 && rise[faces[f]] < -0.99f * Under && rise[faces[f + 1]] < -0.99f * Under && rise[faces[f + 2]] < -0.99f * Under) { f += 2; continue; }
                int i = faces[f];
                if (!kept.TryGetValue(i, out int k))
                {
                    k = into.points.Count;
                    kept[i] = k;
                    Matrix4x4 back = Blend(turn, hold[i], most).inverse;
                    Vector3 p = back.MultiplyPoint3x4(at[i] + lift[i]);
                    into.points.Add(p);
                    into.sunk.Add(back.MultiplyPoint3x4(at[i] - soft[i] * Melted) - p);
                    into.weights.Add(hold[i]);
                }
                into.triangles.Add(k);
            }
            return into.triangles.Count > 0;
        }

        static Matrix4x4[] turns = new Matrix4x4[0];

        static Matrix4x4[] Turns(Skin skin, Matrix4x4[] bones)
        {
            if (turns.Length < skin.binds.Length) turns = new Matrix4x4[skin.binds.Length];
            for (int b = 0; b < skin.binds.Length; b++) turns[b] = bones[b] * skin.binds[b];
            return turns;
        }

        // The one matrix a point is drawn through: its bones', by their weights (the first `most` of them, as the engine does).
        static Matrix4x4 Blend(Matrix4x4[] turn, in BoneWeight w, int most)
        {
            if (w.weight0 >= 0.999f || most <= 1 || w.weight1 <= 0f) return turn[w.boneIndex0];
            float a = w.weight0, b = w.weight1, c = most > 2 ? w.weight2 : 0f, d = most > 2 ? w.weight3 : 0f, all = a + b + c + d;
            if (all <= 1e-6f) return turn[w.boneIndex0];
            var sum = new Matrix4x4();
            Add(ref sum, turn[w.boneIndex0], a / all);
            Add(ref sum, turn[w.boneIndex1], b / all);
            if (c > 0f) Add(ref sum, turn[w.boneIndex2], c / all);
            if (d > 0f) Add(ref sum, turn[w.boneIndex3], d / all);
            return sum;
        }

        static void Add(ref Matrix4x4 sum, in Matrix4x4 m, float k)
        {
            sum.m00 += m.m00 * k; sum.m01 += m.m01 * k; sum.m02 += m.m02 * k; sum.m03 += m.m03 * k;
            sum.m10 += m.m10 * k; sum.m11 += m.m11 * k; sum.m12 += m.m12 * k; sum.m13 += m.m13 * k;
            sum.m20 += m.m20 * k; sum.m21 += m.m21 * k; sum.m22 += m.m22 * k; sum.m23 += m.m23 * k;
            sum.m30 += m.m30 * k; sum.m31 += m.m31 * k; sum.m32 += m.m32 * k; sum.m33 += m.m33 * k;
        }

        // Where the ball's way goes into the drawn skin: the bodies that were hit are rounder and smaller than what is seen, so
        // the point the physics gives lies in it or in front of it. Past it altogether: the nearest of it that faces the ball.
        static bool Middle(int[] triangles, Vector3 near, Vector3 way, out Vector3 middle, out Vector3 normal)
        {
            const float before = 0.45f, round = 0.5f;
            Vector3 from = near - way * before;
            float first = 2f * before, nearest = round * round;
            middle = near;
            normal = -way;
            bool met = false, any = false;
            Vector3 close = near;
            for (int t = 0; t < triangles.Length; t += 3)
            {
                Vector3 a = world[triangles[t]];
                float far = (a - near).sqrMagnitude;
                if (far > round * round) continue;
                Vector3 ab = world[triangles[t + 1]] - a, ac = world[triangles[t + 2]] - a;
                Vector3 facing = Vector3.Cross(ab, ac);
                float into = Vector3.Dot(facing, way);
                if (into >= 0f) continue;   // seen from behind
                if (far < nearest) { nearest = far; close = a + (ab + ac) / 3f; any = true; }
                Vector3 p = Vector3.Cross(way, ac);
                float det = Vector3.Dot(ab, p);
                if (det < 1e-12f) continue;
                Vector3 s = from - a;
                float u = Vector3.Dot(s, p) / det;
                if (u < 0f || u > 1f) continue;
                Vector3 q = Vector3.Cross(s, ab);
                float v = Vector3.Dot(way, q) / det;
                if (v < 0f || u + v > 1f) continue;
                float along = Vector3.Dot(ac, q) / det;
                if (along < 0f || along >= first) continue;
                first = along;
                met = true;
            }
            if (met) middle = from + way * first;
            else if (any) middle = close;
            else return false;
            // Which way it faces there: all the skin within a few centimetres, that a rim or a button does not tilt the lump.
            Vector3 sum = Vector3.zero;
            for (int t = 0; t < triangles.Length; t += 3)
            {
                Vector3 a = world[triangles[t]];
                if ((a - middle).sqrMagnitude > 0.0036f) continue;
                Vector3 facing = Vector3.Cross(world[triangles[t + 1]] - a, world[triangles[t + 2]] - a);
                if (Vector3.Dot(facing, way) < 0f) sum += facing;
            }
            if (sum.sqrMagnitude > 1e-16f) normal = sum.normalized;
            return true;
        }

        // The skin's triangles round the middle that look its way, their points made one where several lie at one place.
        static void Cut(Skin skin, Vector3 middle, Vector3 normal, float radius)
        {
            at.Clear();
            hold.Clear();
            faces.Clear();
            spots.Clear();
            var triangles = skin.triangles;
            float reach = radius * Spread;
            for (int t = 0; t < triangles.Length; t += 3)
            {
                Vector3 a = world[triangles[t]], b = world[triangles[t + 1]], c = world[triangles[t + 2]];
                if ((a - middle).sqrMagnitude > 0.25f) continue;
                if (!Within(a, b, c, middle, reach)) continue;
                Vector3 facing = Vector3.Cross(b - a, c - a);
                if (facing.sqrMagnitude < 1e-16f || Vector3.Dot(facing.normalized, normal) < Aside) continue;
                int i = Spot(a, skin.weights[triangles[t]]), j = Spot(b, skin.weights[triangles[t + 1]]), k = Spot(c, skin.weights[triangles[t + 2]]);
                if (i == j || j == k || k == i) continue;
                faces.Add(i); faces.Add(j); faces.Add(k);
            }
        }

        // A triangle that comes nearer to a point than `reach`, near enough: by its own nearest point on the three sides and its
        // middle (they are small against the reach).
        static bool Within(Vector3 a, Vector3 b, Vector3 c, Vector3 p, float reach)
        {
            float r = reach * reach;
            return (a - p).sqrMagnitude < r || (b - p).sqrMagnitude < r || (c - p).sqrMagnitude < r || ((a + b + c) / 3f - p).sqrMagnitude < r
                   || Side(a, b, p) < r || Side(b, c, p) < r || Side(c, a, p) < r;
        }

        static float Side(Vector3 a, Vector3 b, Vector3 p)
        {
            Vector3 ab = b - a;
            float along = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-12f, ab.sqrMagnitude));
            return (a + ab * along - p).sqrMagnitude;
        }

        static int Spot(Vector3 p, in BoneWeight w)
        {
            var key = new Vector3Int(Mathf.RoundToInt(p.x * 4000f), Mathf.RoundToInt(p.y * 4000f), Mathf.RoundToInt(p.z * 4000f));
            if (spots.TryGetValue(key, out int known)) return known;
            spots[key] = at.Count;
            at.Add(p);
            hold.Add(w);
            return at.Count - 1;
        }

        // Every edge longer than Fine is halved, on both its sides alike, until there is none; what is then outside is left out.
        static void Refine(Vector3 middle, float radius)
        {
            float reach = radius * Spread;
            for (int pass = 0; pass < 6; pass++)
            {
                halves.Clear();
                next.Clear();
                bool cut = false;
                for (int f = 0; f < faces.Count; f += 3)
                {
                    int a = faces[f], b = faces[f + 1], c = faces[f + 2];
                    if (!Within(at[a], at[b], at[c], middle, reach)) continue;
                    int ab = Half(a, b), bc = Half(b, c), ca = Half(c, a);
                    int count = (ab >= 0 ? 1 : 0) + (bc >= 0 ? 1 : 0) + (ca >= 0 ? 1 : 0);
                    if (count == 0) { Face(a, b, c); continue; }
                    cut = true;
                    if (count == 3) { Face(a, ab, ca); Face(ab, b, bc); Face(ca, bc, c); Face(ab, bc, ca); continue; }
                    // Turned until the halved edges come first: ab alone, or ab and bc.
                    while (!(ab >= 0 && ca < 0)) { int p = a, q = ab; a = b; b = c; c = p; ab = bc; bc = ca; ca = q; }
                    if (count == 1) { Face(a, ab, c); Face(ab, b, c); }
                    else { Face(ab, b, bc); Face(a, ab, bc); Face(a, bc, c); }
                }
                var was = faces;
                faces = next;
                next = was;
                if (!cut) return;
            }
        }

        static void Face(int a, int b, int c) { next.Add(a); next.Add(b); next.Add(c); }

        static int Half(int a, int b)
        {
            Vector3 p = at[a], q = at[b];
            if ((p - q).sqrMagnitude <= Fine * Fine) return -1;
            long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
            if (halves.TryGetValue(key, out int known)) return known;
            at.Add((p + q) * 0.5f);
            hold.Add(Between(hold[a], hold[b]));
            return halves[key] = at.Count - 1;
        }

        static readonly int[] bone = new int[8];
        static readonly float[] part = new float[8];

        // Half way between two points: what the two hang on together, the four that count most.
        static BoneWeight Between(in BoneWeight a, in BoneWeight b)
        {
            int count = 0;
            void Take(int which, float weight)
            {
                if (weight <= 0f) return;
                for (int i = 0; i < count; i++) if (bone[i] == which) { part[i] += weight; return; }
                bone[count] = which;
                part[count++] = weight;
            }
            Take(a.boneIndex0, a.weight0); Take(a.boneIndex1, a.weight1); Take(a.boneIndex2, a.weight2); Take(a.boneIndex3, a.weight3);
            Take(b.boneIndex0, b.weight0); Take(b.boneIndex1, b.weight1); Take(b.boneIndex2, b.weight2); Take(b.boneIndex3, b.weight3);
            for (int i = 0; i < count && i < 4; i++)
                for (int j = i + 1; j < count; j++)
                    if (part[j] > part[i]) { (part[i], part[j]) = (part[j], part[i]); (bone[i], bone[j]) = (bone[j], bone[i]); }
            float all = 0f;
            for (int i = 0; i < count && i < 4; i++) all += part[i];
            if (all <= 0f) return a;
            float P(int i) => i < count ? part[i] / all : 0f;
            int B(int i) => i < count ? bone[i] : 0;
            return new BoneWeight
            {
                boneIndex0 = B(0), boneIndex1 = B(1), boneIndex2 = B(2), boneIndex3 = B(3), weight0 = P(0), weight1 = P(1), weight2 = P(2), weight3 = P(3),
            };
        }

        // Which way the surface faces at each point, smoothed over its neighbours: snow does not keep every edge under it.
        static void Normals()
        {
            soft.Clear();
            lift.Clear();
            for (int i = 0; i < at.Count; i++) { soft.Add(Vector3.zero); lift.Add(Vector3.zero); }
            for (int f = 0; f < faces.Count; f += 3)
            {
                int a = faces[f], b = faces[f + 1], c = faces[f + 2];
                Vector3 facing = Vector3.Cross(at[b] - at[a], at[c] - at[a]);
                if (facing.sqrMagnitude < 1e-18f) continue;
                facing.Normalize();
                soft[a] += facing; soft[b] += facing; soft[c] += facing;
            }
            for (int turn = 0; turn < 3; turn++)
            {
                for (int i = 0; i < soft.Count; i++) { soft[i] = soft[i].normalized; lift[i] = soft[i]; }
                for (int f = 0; f < faces.Count; f += 3)
                {
                    int a = faces[f], b = faces[f + 1], c = faces[f + 2];
                    Vector3 all = soft[a] + soft[b] + soft[c];
                    lift[a] += all; lift[b] += all; lift[c] += all;
                }
                for (int i = 0; i < soft.Count; i++) soft[i] = lift[i];
            }
            for (int i = 0; i < soft.Count; i++) soft[i] = soft[i].normalized;
        }

        // Each point raised by where it lies between the middle and the outline.
        static void Shape(Vector3 middle, Vector3 normal, float radius, float high, int seed)
        {
            Vector3 side = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right).normalized, up = Vector3.Cross(side, normal);
            rise.Clear();
            for (int i = 0; i < at.Count; i++)
            {
                Vector3 off = (at[i] - middle) / radius;
                rise.Add(Height(Vector3.Dot(off, side), Vector3.Dot(off, up), off.magnitude, high, seed));
                lift[i] = soft[i] * rise[i];
            }
        }

        // ------------------------------------------------------------------ on the map

        const int Rings = 7, Spokes = 20;

        /// <summary>The same on the map, round a place where it was hit: felt for point by point along its normal, the points
        /// given from that place. Where the surface ends, or drops away, the lump ends too.</summary>
        public static bool OnMap(Feel feel, Vector3 middle, Vector3 normal, float radius, float high, int seed, Patch into)
        {
            into.Clear();
            normal = normal.sqrMagnitude > 1e-6f ? normal.normalized : Vector3.up;
            Vector3 side = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right).normalized, up = Vector3.Cross(side, normal);
            const float over = 0.16f;
            void Point(Vector3 on, Vector3 facing, float rise)
            {
                into.points.Add(on + facing * rise - middle);
                into.sunk.Add(facing * (-Melted - rise));
            }
            Vector3 heart = middle;
            if (feel(middle + normal * over, -normal, 2f * over, out Vector3 found, out _)) heart = found;
            Point(heart, normal, Rise(0f, high));
            for (int j = 0; j < Spokes; j++)
            {
                float angle = 2f * Mathf.PI * j / Spokes, reach = radius * Reach(angle, seed);
                Vector3 out_ = side * Mathf.Cos(angle) + up * Mathf.Sin(angle), last = heart, facing = normal;
                bool ended = false;
                for (int k = 1; k <= Rings; k++)
                {
                    float share = Mathf.Pow(k / (float)Rings, 0.8f);
                    if (!ended)
                    {
                        Vector3 want = middle + out_ * (reach * share);
                        bool there = feel(want + normal * over, -normal, 2f * over, out Vector3 on, out Vector3 way);
                        // A step or an edge: it does not lie over that.
                        if (there && Vector3.Dot(way, normal) > 0.35f && (on - last).magnitude < reach * 0.42f) { last = on; facing = (normal + way).normalized; }
                        else ended = true;
                    }
                    float bump = Mathf.PerlinNoise(share * Mathf.Cos(angle) * 2.6f + seed * 3.1f + 40f, share * Mathf.Sin(angle) * 2.6f + 60f) - 0.5f;
                    Point(last, facing, ended ? -Under : Rise(share, high * (1f + 0.55f * bump)));
                }
            }
            for (int j = 0; j < Spokes; j++)
            {
                int a = 1 + j * Rings, b = 1 + (j + 1) % Spokes * Rings;
                into.triangles.Add(0); into.triangles.Add(b); into.triangles.Add(a);
                for (int k = 0; k < Rings - 1; k++)
                {
                    into.triangles.Add(a + k); into.triangles.Add(b + k + 1); into.triangles.Add(a + k + 1);
                    into.triangles.Add(a + k); into.triangles.Add(b + k); into.triangles.Add(b + k + 1);
                }
            }
            return true;
        }
    }
}
