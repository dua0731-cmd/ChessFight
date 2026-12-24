using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ChessFight.RagdollLab.Editor
{
    /// <summary>
    /// The pawn's shoes without the short cream leg on top (R1171; user, 2026-12-25: "그냥 원래 지금 게임 상태에서 다리만 투명하게
    /// 하는 게 제일 베스트인 것 같아"). A leg is one part with its shoe: it hides in the body while the pawn stands and comes out
    /// when it falls. The game draws no back faces, so the hole that a leg leaves is closed with a flat lid of the shoe's colour.
    /// This is for the skin that RagdollLabBuilder bakes from Art/Pawn/Pawn.fbx: the file stays whole, because the ragdoll's feet
    /// are measured on it. The pawns of Pawn Rush and of the emotes lose their legs in their own files, by the same rule
    /// (Tools/CharacterSkins/pawn.py).
    /// </summary>
    public static class PawnLegs
    {
        const float Stripes = 8f;   // of the characters' colour atlas: the legs have the first, the body's, the shoes the second

        /// <summary>Changes the mesh in place. Returns how many triangles the legs had: 0 if they are off already.</summary>
        public static int TakeOff(Mesh mesh, Transform[] bones)
        {
            Vector3[] points = mesh.vertices, normals = mesh.normals;
            Vector2[] uv = mesh.uv;
            BoneWeight[] weights = mesh.boneWeights;
            Matrix4x4[] poses = mesh.bindposes;
            int[] corners = mesh.triangles;

            // Colours part at a vertex of each, so the leg and its shoe meet only where the points are the same.
            var stay = new List<int>();
            var sides = new HashSet<(Vector3, Vector3)>();
            for (int t = 0; t < corners.Length; t += 3)
            {
                int a = corners[t], b = corners[t + 1], c = corners[t + 2];
                bool leg = uv[a].x * Stripes < 1f && bones[weights[a].boneIndex0].name.EndsWith("Foot", StringComparison.Ordinal);
                if (leg) sides.UnionWith(new[] { (points[a], points[b]), (points[b], points[c]), (points[c], points[a]) });
                else stay.AddRange(new[] { a, b, c });
            }
            if (sides.Count == 0) return 0;

            var at = new List<Vector3>();
            var way = new List<Vector3>();
            var like = new List<int>();     // the old vertex whose colour and bones a vertex has
            int Add(int old, Vector3 point, Vector3 normal)
            {
                at.Add(point);
                way.Add(normal);
                like.Add(old);
                return like.Count - 1;
            }

            var triangles = new List<int>();
            var now = new Dictionary<int, int>();
            var rim = new List<(int a, int b)>();
            for (int i = 0; i < stay.Count; i++)
            {
                int a = stay[i], b = stay[i % 3 < 2 ? i + 1 : i - 2];
                if (!now.TryGetValue(a, out int k)) now[a] = k = Add(a, points[a], normals[a]);
                triangles.Add(k);
                if (sides.Contains((points[b], points[a]))) rim.Add((a, b));
            }
            foreach (var hole in rim.GroupBy(side => weights[side.a].boneIndex0))
            {
                Vector3 middle = hole.Aggregate(Vector3.zero, (sum, side) => sum + points[side.a]) / hole.Count();
                Vector3 up = hole.Aggregate(Vector3.zero, (sum, side) => sum + Vector3.Cross(points[side.a] - points[side.b], middle - points[side.b]));
                up /= up.magnitude;         // (not normalized: a metre is a hundredth here, and that calls it too small)
                foreach (var (a, b) in hole)
                    triangles.AddRange(new[] { Add(b, points[b], up), Add(a, points[a], up), Add(a, middle, up) });
            }

            mesh.Clear();
            mesh.vertices = at.ToArray();
            mesh.normals = way.ToArray();
            mesh.uv = like.Select(i => uv[i]).ToArray();
            mesh.boneWeights = like.Select(i => weights[i]).ToArray();
            mesh.bindposes = poses;
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return (corners.Length - stay.Count) / 3;
        }
    }
}
