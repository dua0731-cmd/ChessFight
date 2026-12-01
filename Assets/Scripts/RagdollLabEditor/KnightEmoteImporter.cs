using UnityEditor;

namespace ChessFight.RagdollLab.Editor
{
    /// <summary>
    /// On top of the emote import rules (PawnEmoteImporter): the knight emote models keep their hierarchy and their
    /// materials' slot order, and their curves come in uncompressed. No blend shapes: the pennant cloth is built in code.
    /// </summary>
    public sealed class KnightEmoteImporter : AssetPostprocessor
    {
        const string Root = "Assets/Resources/Emotes/Knight/";

        public override int GetPostprocessOrder() => 10;     // after the shared emote rules
        public override uint GetVersion() => 1;

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Root, System.StringComparison.Ordinal)) return;
            var model = (ModelImporter)assetImporter;
            model.preserveHierarchy = true;
            model.animationType = ModelImporterAnimationType.Legacy;
            model.animationCompression = ModelImporterAnimationCompression.Off;
            model.materialImportMode = ModelImporterMaterialImportMode.None;
        }
    }
}
