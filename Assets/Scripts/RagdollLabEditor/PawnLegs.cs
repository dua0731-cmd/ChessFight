using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ChessFight.RagdollLab.Editor
{
    /// <summary>
    /// The pawn's shoes without the short cream leg on top (R1171; user, 2026-12-25: "그냥 원래 지금 게임 상태에서 다리만 투명하게
    /// 하는 게 제일 베스트인 것 같아"). A leg is one part with its shoe: it hides in the body while the pawn stands and comes out
    /// when it falls. It leaves a hole, and the game draws no back faces. A flat lid still looked open (user, the same day:
    /// "윗부분이 뚫려 있는 것처럼 보여. 그걸 막아야 되지 않을까?"), so the shoe's own round goes on over it: the two rings of faces
    /// that ran up to the leg go with it, and a dome that leaves the shoe at the shoe's own slope closes the rest.
    /// This is for the skin that RagdollLabBuilder bakes from Art/Pawn/Pawn.fbx: the file stays whole, because the ragdoll's feet
    /// are measured on it. The pawns of Pawn Rush and of the emotes lose their legs in their own files, by the same rule and with
    /// the same numbers (Tools/CharacterSkins/pawn.py).
    /// The mesh has the file's axes, z up, and a unit is a hundred metres: Unity's own normalized and == take such lengths for none.
    /// </summary>
    public static class PawnLegs
    {
        const float Stripes = 8f;   // of the characters' colour atlas: the legs have the first, the body's, the shoes the second
        const int Neck = 2;         // rings of the shoe's faces that go with the leg
        const float High = .25f;    // the dome's middle over the hole's edge, in the hole's radii
        const float Lean = .32f;    // how it still rises to the heel there
        const float Steep = 1f;     // the most that it falls at the edge: more would make a hump of it
        static readonly float[] Rings = { .84f, .66f, .47f, .27f };     // the dome's, over the hole's size

        /// <summary>Changes the mesh in place. Returns how many triangles the legs had: 0 if they are off already.</summary>
        public static int TakeOff(Mesh mesh, Transform[] bones)
        {
            List<Vector3> points = mesh.vertices.ToList(), normals = mesh.normals.ToList();
            List<Vector2> uv = mesh.uv.ToList();
            List<BoneWeight> weights = mesh.boneWeights.ToList();
            Matrix4x4[] poses = mesh.bindposes;
            int[] corners = mesh.triangles;

            var stay = new List<int>();
            var feet = new Dictionary<int, (List<int[]> leg, List<int[]> shoe)>();
            for (int t = 0; t < corners.Length; t += 3)
            {
                int[] face = { corners[t], corners[t + 1], corners[t + 2] };
                int bone = weights[face[0]].boneIndex0;
                if (!bones[bone].name.EndsWith("Foot", StringComparison.Ordinal))
                {
                    stay.AddRange(face);
                    continue;
                }
                if (!feet.TryGetValue(bone, out var foot)) feet[bone] = foot = (new List<int[]>(), new List<int[]>());
                (uv[face[0]].x * Stripes < 1f ? foot.leg : foot.shoe).Add(face);
            }
            int gone = feet.Values.Sum(foot => foot.leg.Count);
            if (gone == 0) return 0;

            foreach ((List<int[]> off, List<int[]> shoe) in feet.Values)
            {
                for (int ring = 0; ring < Neck; ring++)
                {
                    var edge = new HashSet<Vector3>(Hole(shoe, off).Select(side => points[side.a]));
                    off.AddRange(shoe.Where(face => face.Any(i => edge.Contains(points[i]))));
                    shoe.RemoveAll(face => face.Any(i => edge.Contains(points[i])));
                }
                List<(int a, int b)> hole = Hole(shoe, off);
                stay.AddRange(shoe.SelectMany(face => face));
                Close(shoe, hole);
                Patch(shoe, hole);
            }

            int[] used = stay.Distinct().ToArray();
            Dictionary<int, int> now = Enumerable.Range(0, used.Length).ToDictionary(i => used[i]);
            mesh.Clear();
            mesh.vertices = used.Select(i => points[i]).ToArray();
            mesh.normals = used.Select(i => normals[i]).ToArray();
            mesh.uv = used.Select(i => uv[i]).ToArray();
            mesh.boneWeights = used.Select(i => weights[i]).ToArray();
            mesh.bindposes = poses;
            mesh.SetTriangles(stay.Select(i => now[i]).ToList(), 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return gone;

            // The sides of the shoe's faces that a face which goes shares. Colours part at a vertex of each, so faces meet where
            // their points are the same.
            List<(int a, int b)> Hole(List<int[]> shoe, List<int[]> off)
            {
                var sides = new HashSet<(Vector3, Vector3)>(Sides(off).Select(side => (points[side.a], points[side.b])));
                return Sides(shoe).Where(side => sides.Contains((points[side.b], points[side.a]))).ToList();
            }

            // A vertex with an old one's colour and bones.
            int Add(int like, Vector3 point, Vector3 normal)
            {
                points.Add(point);
                normals.Add(normal);
                uv.Add(uv[like]);
                weights.Add(weights[like]);
                return points.Count - 1;
            }

            // The dome. Every way from the hole's middle to its edge is one cubic, so that the toe's slope goes on over the hole and
            // rounds off at the heel.
            void Close(List<int[]> shoe, List<(int a, int b)> hole)
            {
                int n = hole.Count, first = points.Count;
                int[] after = hole.Select(side => hole.FindIndex(next => points[next.a].Equals(points[side.b]))).ToArray();
                Vector3 middle = Mean(hole.Select(side => points[side.a]));
                float high = middle.z + High * hole.Average(side => ((Vector2)(points[side.a] - middle)).magnitude);
                Vector2 heel = middle - Mean(shoe.SelectMany(face => face).Select(i => points[i]).Distinct());
                heel /= heel.magnitude;
                foreach (float u in Rings)
                    foreach ((int a, int _) in hole)
                    {
                        Vector2 side = points[a] - middle;
                        float lean = Lean * Vector2.Dot(side, heel), down = points[a].z - high;
                        float fall = Mathf.Min(Steep * side.magnitude, Vector2.Dot(normals[a], side) / normals[a].z);
                        float z = high + u * (lean + u * (3f * down - 2f * lean + fall + u * (lean - fall - 2f * down)));
                        Add(a, new Vector3(middle.x + u * side.x, middle.y + u * side.y, z), Vector3.zero);
                    }
                int top = Add(hole[0].a, new Vector3(middle.x, middle.y, high), Vector3.zero);

                int At(int ring, int i) => ring == 0 ? hole[i].a : first + (ring - 1) * n + i;
                var faces = new List<int[]>();
                for (int i = 0; i < n; i++)
                {
                    int j = after[i];
                    for (int ring = 0; ring < Rings.Length; ring++)
                    {
                        faces.Add(new[] { At(ring, j), At(ring, i), At(ring + 1, j) });
                        faces.Add(new[] { At(ring, i), At(ring + 1, i), At(ring + 1, j) });
                    }
                    faces.Add(new[] { At(Rings.Length, j), At(Rings.Length, i), top });
                }
                foreach (int[] face in faces)
                {
                    Vector3 look = Vector3.Cross(points[face[1]] - points[face[0]], points[face[2]] - points[face[0]]);
                    foreach (int i in face)
                        if (i >= first) normals[i] += look;
                }
                for (int i = first; i < points.Count; i++) normals[i] /= normals[i].magnitude;
                stay.AddRange(faces.SelectMany(face => face));
            }

            // What else is open in the shoe: a slit that each sole has always had, 3 cm long, where two faces of the model lie over
            // each other instead of side by side. Its sides are those that no face shares from across.
            void Patch(List<int[]> shoe, List<(int a, int b)> hole)
            {
                ILookup<(Vector3, Vector3), int> sides = Sides(shoe).ToLookup(side => (points[side.a], points[side.b]), side => side.a);
                var closed = new HashSet<(Vector3, Vector3)>(hole.Select(side => (points[side.a], points[side.b])));
                var before = new Dictionary<Vector3, int>();
                foreach (var side in sides)
                {
                    (Vector3 a, Vector3 b) = side.Key;
                    if (side.Count() > sides[(b, a)].Count() && !closed.Contains(side.Key)) before[b] = side.First();
                }
                while (before.Count > 0)
                {
                    var loop = new List<int>();
                    for (Vector3 at = before.Keys.First(); before.TryGetValue(at, out int next); at = points[next])
                    {
                        before.Remove(at);
                        loop.Add(next);
                    }
                    var places = new HashSet<Vector3>(loop.Select(i => points[i]));
                    Vector3 look = shoe.SelectMany(face => face).Where(i => places.Contains(points[i])).Aggregate(Vector3.zero, (sum, i) => sum + normals[i]);
                    look /= look.magnitude;
                    int[] rim = loop.Select(i => Add(i, points[i], look)).ToArray();
                    for (int k = 2; k < rim.Length; k++)
                    {
                        Vector3 a = points[rim[0]], b = points[rim[k - 1]], c = points[rim[k]];
                        if (Vector3.Dot(Vector3.Cross(b - a, c - a), look) > 0f) stay.AddRange(new[] { rim[0], rim[k - 1], rim[k] });
                    }
                }
            }
        }

        static IEnumerable<(int a, int b)> Sides(IEnumerable<int[]> faces) =>
            faces.SelectMany(face => new[] { (face[0], face[1]), (face[1], face[2]), (face[2], face[0]) });

        static Vector3 Mean(IEnumerable<Vector3> points)
        {
            Vector3 sum = Vector3.zero;
            int count = 0;
            foreach (Vector3 point in points)
            {
                sum += point;
                count++;
            }
            return sum / count;
        }
    }
}
