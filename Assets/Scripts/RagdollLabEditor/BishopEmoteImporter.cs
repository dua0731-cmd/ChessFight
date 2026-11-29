using UnityEditor;

namespace ChessFight.RagdollLab.Editor
{
    /// <summary>
    /// On top of the emote import rules (PawnEmoteImporter): the bishop models stay readable, so the batch check can
    /// measure where the ball hands are against the Blender preview, and keep the order of their material slots.
    /// </summary>
    public sealed class BishopEmoteImporter : AssetPostprocessor
    {
        const string Root = "Assets/Resources/Emotes/Bishop/";

        public override int GetPostprocessOrder() => 10;     // after the shared emote rules
        public override uint GetVersion() => 1;

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Root, System.StringComparison.Ordinal)) return;
            var model = (ModelImporter)assetImporter;
            model.isReadable = true;
            model.optimizeMeshVertices = true;
            model.preserveHierarchy = true;
            model.animationType = ModelImporterAnimationType.Legacy;
            model.animationCompression = ModelImporterAnimationCompression.Off;
            model.materialImportMode = ModelImporterMaterialImportMode.None;
        }
    }
}
