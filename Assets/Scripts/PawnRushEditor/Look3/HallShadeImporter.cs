// JY's look (2026-12-27): reads a hall's shadow stand-ins (.cfshade, written by look3/shade.py): a few large faces and coarse statues,
// and one plane square to the sun, far over the hall, that wears the roof as a mask. Nothing of it is seen.
using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush.Editor
{
    [ScriptedImporter(1, "cfshade")]
    public sealed class HallShadeImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext ctx)
        {
            byte[] file = File.ReadAllBytes(ctx.assetPath);
            if (Encoding.ASCII.GetString(file, 0, 4) != "CFS1") { ctx.LogImportError("Not shadow stand-ins: " + ctx.assetPath); return; }
            int triangles = BitConverter.ToInt32(file, 4), at = 8;
            var plane = new Vector3[4];
            for (int k = 0; k < 4; k++, at += 12) plane[k] = Point(file, at);
            var root = new GameObject(Path.GetFileNameWithoutExtension(ctx.assetPath));
            string folder = Path.GetDirectoryName(ctx.assetPath).Replace('\\', '/');

            var corners = new Vector3[triangles * 3];
            var index = new int[corners.Length];
            for (int k = 0; k < corners.Length; k++, at += 12) { corners[k] = Point(file, at); index[k] = k; }
            var low = new Mesh { name = "Stand-ins", indexFormat = IndexFormat.UInt32, vertices = corners, uv = new Vector2[corners.Length], triangles = index };
            MeshUtility.Optimize(low);
            Part(ctx, root, low, folder + "/Hall3_Shade.mat");
            var roof = new Mesh { name = "Roof mask", vertices = plane, uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up }, triangles = new[] { 0, 1, 2, 0, 2, 3 } };
            Part(ctx, root, roof, folder + "/Hall3_ShadeRoof.mat");
            ctx.AddObjectToAsset("shade", root);
            ctx.SetMainObject(root);
        }

        static void Part(AssetImportContext ctx, GameObject root, Mesh mesh, string material)
        {
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            ctx.AddObjectToAsset(mesh.name, mesh);
            var go = new GameObject(mesh.name);
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
            r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(material);
            if (r.sharedMaterial == null) ctx.DependsOnSourceAsset(material);
        }

        static Vector3 Point(byte[] b, int at) => new Vector3(BitConverter.ToSingle(b, at), BitConverter.ToSingle(b, at + 4), BitConverter.ToSingle(b, at + 8));
    }
}
