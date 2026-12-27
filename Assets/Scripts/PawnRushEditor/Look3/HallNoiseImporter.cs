// JY's look (2026-12-27): the block of solid noise (.cfnoise, written by look3/d_noise.py) the stone's marble is reckoned from.
using System;
using System.IO;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace ChessFight.PawnRush.Editor
{
    [ScriptedImporter(1, "cfnoise")]
    public sealed class HallNoiseImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext ctx)
        {
            byte[] file = File.ReadAllBytes(ctx.assetPath);
            int side = BitConverter.ToInt32(file, 0);
            var block = new Texture3D(side, side, side, TextureFormat.RGBA32, true) { name = Path.GetFileNameWithoutExtension(ctx.assetPath), wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
            var texels = new byte[file.Length - 4];
            Buffer.BlockCopy(file, 4, texels, 0, texels.Length);
            block.SetPixelData(texels, 0);
            block.Apply(true, true);
            ctx.AddObjectToAsset("noise", block);
            ctx.SetMainObject(block);
        }
    }
}
