using UnityEditor;
using UnityEngine;

namespace ChessFight.RagdollLab.Editor
{
    /// <summary>
    /// The pawn emote models and sounds (Assets/Resources/Emotes, made by ArtSource/Emotes/Pawn) come in as the game
    /// plays them: a legacy clip sampled by time, no materials of their own (the team's is put on at run time),
    /// uncompressed curves, and the FBX's own hierarchy kept so the curve paths match.
    /// </summary>
    public sealed class PawnEmoteImporter : AssetPostprocessor
    {
        const string Root = "Assets/Resources/Emotes/";

        public override uint GetVersion() => 1;

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Root, System.StringComparison.Ordinal)) return;
            var model = (ModelImporter)assetImporter;
            model.preserveHierarchy = true;
            model.animationType = ModelImporterAnimationType.Legacy;
            model.importAnimation = true;
            model.animationCompression = ModelImporterAnimationCompression.Off;
            model.materialImportMode = ModelImporterMaterialImportMode.None;
            model.importCameras = false;
            model.importLights = false;
            model.importBlendShapes = false;
            model.optimizeGameObjects = false;
            model.isReadable = false;
        }

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(Root, System.StringComparison.Ordinal)) return;
            ((AudioImporter)assetImporter).forceToMono = true;
        }
    }
}
