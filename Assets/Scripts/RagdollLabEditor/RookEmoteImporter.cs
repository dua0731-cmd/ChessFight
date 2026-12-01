using UnityEditor;

namespace ChessFight.RagdollLab.Editor
{
    /// <summary>
    /// On top of the emote import rules (PawnEmoteImporter): the rook models keep their blend shapes - the waving
    /// flags of the taunt and the war flag of the fury - and their materials' slot order.
    /// </summary>
    public sealed class RookEmoteImporter : AssetPostprocessor
    {
        const string Root = "Assets/Resources/Emotes/Rook/";

        public override int GetPostprocessOrder() => 10;     // after the shared emote rules
        public override uint GetVersion() => 1;

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Root, System.StringComparison.Ordinal)) return;
            var model = (ModelImporter)assetImporter;
            model.importBlendShapes = true;
            model.optimizeMeshVertices = true;
            model.preserveHierarchy = true;
            model.animationType = ModelImporterAnimationType.Legacy;
            model.animationCompression = ModelImporterAnimationCompression.Off;
            model.materialImportMode = ModelImporterMaterialImportMode.None;
        }
    }
}
