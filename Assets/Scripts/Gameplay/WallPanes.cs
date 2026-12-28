using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.Gameplay
{
    // R1217: flat panes in a map's own material that close a gap between two of its models (a dressing's walls that do not
    // meet, a doorway without jambs). Their picture repeats once a metre, as the maps' seamless materials are made to.
    // Pictures only.
    public static class WallPanes
    {
        // `corners`: four a pane in the parent's frame, clockwise as seen from the side it shows, from its lower left on.
        public static GameObject Hang(Transform parent, string name, Material material, params Vector3[] corners)
        {
            if (material == null || corners.Length < 4) return null;
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var order = new List<int>();
            for (int i = 0; i + 3 < corners.Length; i += 4)
            {
                Vector3 up = (corners[i + 1] - corners[i]).normalized, right = (corners[i + 3] - corners[i]).normalized;
                var normal = Vector3.Cross(up, right).normalized;
                int k = points.Count;
                for (int c = 0; c < 4; c++)
                {
                    points.Add(corners[i + c]);
                    normals.Add(normal);
                    uvs.Add(new Vector2(Vector3.Dot(corners[i + c], right), Vector3.Dot(corners[i + c], up)));
                }
                order.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(order, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            var panes = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            panes.transform.SetParent(parent, false);
            panes.GetComponent<MeshFilter>().sharedMesh = mesh;
            var picture = panes.GetComponent<MeshRenderer>();
            picture.sharedMaterial = material;
            picture.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;
            return panes;
        }
    }
}
