using System.Collections.Generic;
using UnityEngine;
using T = ChessFight.RagdollLab.QueenBladeTuning;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1252 (dy 2026-12-30: "칼은 이상한 디자인보다 그냥 칼이 나을 것 같아. 디자인은 체스랑 관련 있게 좀 멋있게 해서"): the queen's
    /// greatsword, made in code. A real greatsword - a long straight steel blade with a fuller, bevelled edges and a point, a
    /// waisted base with two small parrying spikes - whose hilt is a turned chess queen: standing point down in the floor, it is a
    /// queen piece on its foot (the guard), its slender body the grip, its coronet with its pearls and its ball the pommel. The guard's
    /// two ends are pawns' heads; her crown stands out in gold at the blade's base, a line of gold runs down the fuller.
    /// The sword's own frame (QueenBladeTuning): z from the middle of the grip to the tip, x along the guard, y off the flat.
    /// </summary>
    public static class QueenBladeMesh
    {
        static Mesh steel, gold, grip, aura, piece;

        static Vector2 V(float x, float y) => new Vector2(x, y);

        /// <summary>One station along the blade: how far along, its half width, half thickness, the fuller's half width and depth, and how
        /// high the flat still is where the bevel begins (share of the half thickness).</summary>
        struct Cut
        {
            public float z, w, h, f, d, b;
            public Cut(float z, float w, float h, float f, float d, float b) { this.z = z; this.w = w; this.h = h; this.f = f; this.d = d; this.b = b; }
        }

        static readonly Cut[] Cuts =
        {
            new Cut(0.20f, 0.088f, 0.030f, 0.030f, 0.0f, 0.95f),
            new Cut(0.41f, 0.088f, 0.030f, 0.032f, 0.0f, 0.95f),
            new Cut(0.50f, T.HalfWide, 0.028f, 0.040f, 0.013f, 0.86f),
            new Cut(0.80f, T.HalfWide * 0.97f, 0.026f, 0.039f, 0.013f, 0.86f),
            new Cut(1.15f, T.HalfWide * 0.92f, 0.024f, 0.036f, 0.011f, 0.84f),
            new Cut(1.36f, T.HalfWide * 0.88f, 0.023f, 0.0005f, 0.0f, 0.62f),
            new Cut(1.58f, T.HalfWide * 0.82f, 0.021f, 0.0005f, 0.0f, 0.55f),
            new Cut(1.74f, T.HalfWide * 0.60f, 0.017f, 0.0005f, 0.0f, 0.55f),
            new Cut(T.Tip, 0.001f, 0.002f, 0.0005f, 0.0f, 0.55f),
        };

        /// <summary>The section's points on one side of one face, from the middle out to the edge (across, up).</summary>
        static Vector2[] Section(Cut c) => new[] { V(0f, c.h - c.d), V(c.f, c.h), V(Mathf.Max(c.f, c.w * 0.70f), c.h * c.b), V(c.w, 0f) };

        public static Mesh Steel()
        {
            if (steel != null) return steel;
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var tri = new List<int>();
            void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
            {
                Vector3 normal = Vector3.Cross(c - a, d - b);
                if (normal.sqrMagnitude < 1e-14f) return;
                normal.Normalize();
                if (Vector3.Dot(normal, outward) < 0f)
                {
                    normal = -normal;
                    (b, d) = (d, b);
                }
                int s = v.Count;
                v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                for (int i = 0; i < 4; i++) n.Add(normal);
                // (Unity: clockwise seen from outside. Cross(c - a, d - b) points to the side they run counter-clockwise on... in a
                // left-handed frame that is the side they show on.)
                tri.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });
            }
            for (int i = 0; i < Cuts.Length - 1; i++)
            {
                var p = Section(Cuts[i]);
                var q = Section(Cuts[i + 1]);
                for (int up = -1; up <= 1; up += 2)
                    for (int side = -1; side <= 1; side += 2)
                        for (int k = 0; k < 3; k++)
                        {
                            Vector3 P(Vector2 at, float z) => new Vector3(at.x * side, at.y * up, z);
                            Vector2 mid = (p[k] + p[k + 1]) * 0.5f;
                            Vector3 outward = new Vector3(side * (k == 2 ? 0.6f : 0f), up, 0f);
                            if (k == 0) outward = new Vector3(-side * 0.2f, up, 0f);   // (the fuller's own slope looks inward)
                            Face(P(p[k], Cuts[i].z), P(q[k], Cuts[i + 1].z), P(q[k + 1], Cuts[i + 1].z), P(p[k + 1], Cuts[i].z), outward);
                        }
            }
            // The parrying spikes, at the head of the waisted base: a flat little thorn either side.
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 root0 = new Vector3(side * 0.082f, 0f, 0.330f), root1 = new Vector3(side * 0.082f, 0f, 0.430f), tip = new Vector3(side * 0.205f, 0f, 0.452f);
                Vector3 ridge = new Vector3(side * 0.086f, 0.026f, 0.392f), under = new Vector3(ridge.x, -ridge.y, ridge.z);
                foreach (var r in new[] { ridge, under })
                {
                    Vector3 o = new Vector3(0f, r.y, 0f);
                    Tri(v, n, tri, root0, tip, r, o);
                    Tri(v, n, tri, tip, root1, r, o);
                }
            }
            steel = new Mesh { name = "Queen's greatsword (steel)", hideFlags = HideFlags.HideAndDontSave };
            steel.SetVertices(v);
            steel.SetNormals(n);
            steel.SetTriangles(tri, 0);
            steel.RecalculateBounds();
            return steel;
        }

        static void Tri(List<Vector3> v, List<Vector3> n, List<int> tri, Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
            if (Vector3.Dot(normal, outward) < 0f)
            {
                normal = -normal;
                (b, c) = (c, b);
            }
            int s = v.Count;
            v.Add(a); v.Add(b); v.Add(c);
            for (int i = 0; i < 3; i++) n.Add(normal);
            tri.AddRange(new[] { s, s + 1, s + 2 });
        }

        /// <summary>What is gold: the guard with its two pawns' heads, the foot the grip stands on, the collar, the coronet with its
        /// pearls and the ball, the crown at the blade's base, the line down the fuller.</summary>
        public static Mesh Gold()
        {
            if (gold != null) return gold;
            var b = new SkillMeshes.Builder();   // (y along the sword; turned below)
            // The guard: bent a little towards the point, a pawn's head on each end.
            for (int side = -1; side <= 1; side += 2)
            {
                b.Tube(new[] { new Vector3(0f, 0.192f, 0f), new Vector3(side * 0.12f, 0.196f, 0f), new Vector3(side * 0.21f, 0.212f, 0f), new Vector3(side * 0.285f, 0.242f, 0f) },
                       new[] { 0.046f, 0.042f, 0.034f, 0.026f }, 12, false);
                Vector3 end = new Vector3(side * 0.288f, 0.244f, 0f), way = new Vector3(side * 0.94f, 0.34f, 0f).normalized;
                b.Tube(new[] { end - way * 0.012f, end, end + way * 0.012f }, new[] { 0.030f, 0.048f, 0.030f }, 14, false);
                b.Sphere(end + way * 0.050f, 0.050f, 16);
            }
            b.RoundBox(new Vector3(0f, 0.196f, 0f), new Vector3(0.235f, 0.084f, 0.112f), 0.022f);
            // The queen's foot, against the guard.
            b.Lathe(new[] { V(0.037f, 0.104f), V(0.050f, 0.108f), V(0.054f, 0.116f), V(0.050f, 0.124f), V(0.058f, 0.132f), V(0.074f, 0.142f), V(0.078f, 0.152f), V(0.078f, 0.170f) }, 24);
            // The collar, the coronet and its dome (the pommel's end is this lathe's foot).
            b.Lathe(new[] { V(0f, -0.336f), V(0.022f, -0.335f), V(0.046f, -0.328f), V(0.058f, -0.318f), V(0.060f, -0.310f), V(0.076f, -0.308f), V(0.084f, -0.300f), V(0.083f, -0.288f),
                            V(0.066f, -0.256f), V(0.050f, -0.228f), V(0.042f, -0.208f), V(0.056f, -0.203f), V(0.062f, -0.194f), V(0.056f, -0.185f), V(0.038f, -0.180f) }, 24);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 2f / 8f;
                b.Sphere(new Vector3(Mathf.Cos(a) * 0.075f, -0.314f, Mathf.Sin(a) * 0.075f), 0.0155f, 10);
            }
            b.Sphere(new Vector3(0f, -0.352f, 0f), 0.030f, 14);
            // Her crown on the blade's base, standing out of both faces.
            var crown = new[]
            {
                V(-0.044f, 0f), V(0.044f, 0f), V(0.049f, 0.030f), V(0.066f, 0.074f), V(0.036f, 0.050f), V(0.026f, 0.088f), V(0.012f, 0.052f), V(0f, 0.100f),
                V(-0.012f, 0.052f), V(-0.026f, 0.088f), V(-0.036f, 0.050f), V(-0.066f, 0.074f), V(-0.049f, 0.030f),
            };
            int from = b.v.Count;
            b.RoundedExtrude(crown, 0.076f, 0.006f, 2);
            for (int i = from; i < b.v.Count; i++) b.v[i] += new Vector3(0f, 0.272f, 0f);
            foreach (var tip in new[] { V(0.066f, 0.074f), V(0.026f, 0.088f), V(0f, 0.100f), V(-0.026f, 0.088f), V(-0.066f, 0.074f) })
                for (int face = -1; face <= 1; face += 2) b.Sphere(new Vector3(tip.x, tip.y + 0.276f, face * 0.030f), 0.0105f, 8);
            // The line down the fuller, a lozenge at its end.
            b.RoundBox(new Vector3(0f, 0.80f, 0f), new Vector3(0.0125f, 0.66f, 0.040f), 0.003f, default, 1);
            b.RoundBox(new Vector3(0f, 1.155f, 0f), new Vector3(0.034f, 0.034f, 0.040f), 0.003f, Quaternion.Euler(0f, 0f, 45f), 1);
            gold = Turned(b, "Queen's greatsword (gold)");
            return gold;
        }

        /// <summary>The grip: the queen's slender body, wound with cord.</summary>
        public static Mesh Grip()
        {
            if (grip != null) return grip;
            var b = new SkillMeshes.Builder();
            var line = new List<Vector2>();
            const int Turns = 13;
            for (int i = 0; i <= Turns * 4; i++)
            {
                float u = i / (Turns * 4f), waist = 0.036f + 0.007f * Mathf.Sin(u * Mathf.PI);
                line.Add(V(waist + 0.0028f * Mathf.Sin(i * Mathf.PI * 0.5f), Mathf.Lerp(-0.184f, 0.110f, u)));
            }
            b.Lathe(line.ToArray(), 18);
            grip = Turned(b, "Queen's greatsword (grip)");
            return grip;
        }

        /// <summary>The light round the blade: a band along each edge, in the blade's own plane (u along it, v from the steel out). The steel itself
        /// stays bare: it must look like a sword, not like a lamp.</summary>
        public static Mesh Aura()
        {
            if (aura != null) return aura;
            const float Out = 0.085f;
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var tri = new List<int>();
            for (int side = -1; side <= 1; side += 2)
            {
                int from = v.Count;
                for (int i = 0; i < Cuts.Length; i++)
                {
                    var c = Cuts[i];
                    bool tip = i == Cuts.Length - 1;
                    float u = (c.z - Cuts[0].z) / (T.Tip - Cuts[0].z), grow = Mathf.Lerp(0.35f, 1f, Mathf.Clamp01(u * 4f));
                    v.Add(new Vector3(side * Mathf.Max(0f, c.w - 0.012f), 0f, tip ? c.z - 0.03f : c.z));
                    v.Add(new Vector3(side * (tip ? 0f : c.w + Out * grow), 0f, tip ? c.z + Out * 1.7f : c.z + 0.02f));
                    uv.Add(new Vector2(u, 0f));
                    uv.Add(new Vector2(u, 1f));
                }
                for (int i = from; i < v.Count - 2; i += 2) tri.AddRange(new[] { i, i + 1, i + 2, i + 1, i + 3, i + 2 });
            }
            aura = new Mesh { name = "Queen's greatsword (light)", hideFlags = HideFlags.HideAndDontSave };
            aura.SetVertices(v);
            aura.SetUVs(0, uv);
            aura.SetTriangles(tri, 0);
            aura.RecalculateNormals();
            aura.RecalculateBounds();
            var white = new Color[aura.vertexCount];
            for (int i = 0; i < white.Length; i++) white[i] = Color.white;
            aura.colors = white;   // (Skill Glow is tinted by them)
            return aura;
        }

        /// <summary>A queen of the chess set, 1 m tall, standing on its foot: the heavy look's giant (its uv: round and up, for the light in it).</summary>
        public static Mesh Piece()
        {
            if (piece != null) return piece;
            var b = new SkillMeshes.Builder();
            b.Lathe(new[]
            {
                V(0f, 0f), V(0.225f, 0f), V(0.236f, 0.012f), V(0.236f, 0.036f), V(0.222f, 0.050f), V(0.209f, 0.055f), V(0.215f, 0.070f), V(0.204f, 0.092f), V(0.176f, 0.116f),
                V(0.150f, 0.134f), V(0.156f, 0.146f), V(0.145f, 0.160f), V(0.116f, 0.200f), V(0.093f, 0.270f), V(0.079f, 0.360f), V(0.072f, 0.460f), V(0.073f, 0.550f), V(0.081f, 0.620f),
                V(0.102f, 0.634f), V(0.130f, 0.645f), V(0.131f, 0.656f), V(0.105f, 0.666f), V(0.085f, 0.673f), V(0.098f, 0.685f), V(0.100f, 0.695f), V(0.080f, 0.706f),
                V(0.076f, 0.722f), V(0.086f, 0.770f), V(0.109f, 0.830f), V(0.136f, 0.880f), V(0.140f, 0.889f), V(0.131f, 0.894f), V(0.110f, 0.896f), V(0.100f, 0.906f), V(0.070f, 0.930f), V(0.030f, 0.946f), V(0f, 0.950f),
            }, 40);
            for (int i = 0; i < 9; i++)
            {
                float a = i * Mathf.PI * 2f / 9f;
                b.Sphere(new Vector3(Mathf.Cos(a) * 0.132f, 0.902f, Mathf.Sin(a) * 0.132f), 0.0185f, 10);
            }
            b.Sphere(new Vector3(0f, 0.971f, 0f), 0.030f, 16);
            piece = b.Build("Queen of light");
            var at = piece.vertices;
            var uv = new Vector2[at.Length];
            var tint = new Color[at.Length];
            for (int i = 0; i < at.Length; i++)
            {
                uv[i] = new Vector2(Mathf.Abs(Mathf.Atan2(at[i].z, at[i].x)) / Mathf.PI, at[i].y);
                tint[i] = Color.white;
            }
            piece.uv = uv;
            piece.colors = tint;   // (Skill Glow is tinted by them)
            return piece;
        }

        /// <summary>Built upright (y towards the point), laid into the sword's own frame (z towards it).</summary>
        static Mesh Turned(SkillMeshes.Builder b, string name)
        {
            for (int i = 0; i < b.v.Count; i++)
            {
                var p = b.v[i];
                b.v[i] = new Vector3(p.x, -p.z, p.y);
            }
            return b.Build(name);
        }
    }
}
