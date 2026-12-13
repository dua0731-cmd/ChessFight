using UnityEditor;
using UnityEngine;

namespace ChessFight.PawnRush.Editor
{
    // Import settings for the portrait gallery's rigged people only (pg-floor, 2026-12-13): an FBX named <name>_rigged.fbx
    // under Resources/PortraitGallery/Models/ (ArtSource/PawnRush/PortraitGalleryModels/pg_rig.py) comes in as a Legacy
    // animation, every clip looping, so PortraitGalleryPerson (PortraitGalleryDressing.Motion.cs) can set each clip's time
    // from the obstacle clock without an animator controller. Every other gallery FBX keeps its .meta as pg_kit wrote it.
    public sealed class PortraitGalleryModelImport : AssetPostprocessor
    {
        const string Folder = "Assets/Resources/PortraitGallery/Models/";

        static bool Ours(string path) =>
            path.Replace('\\', '/').StartsWith(Folder, System.StringComparison.Ordinal) &&
            path.EndsWith("_rigged.fbx", System.StringComparison.OrdinalIgnoreCase);

        void OnPreprocessModel()
        {
            if (!Ours(assetPath) || !(assetImporter is ModelImporter m)) return;
            m.useFileScale = true;
            m.addCollider = false;
            m.importCameras = false;
            m.importLights = false;
            m.animationType = ModelImporterAnimationType.Legacy;
            m.importAnimation = true;
        }

        void OnPreprocessAnimation()
        {
            if (!Ours(assetPath) || !(assetImporter is ModelImporter m)) return;
            var clips = m.defaultClipAnimations;
            for (int i = 0; i < clips.Length; i++)
            {
                clips[i].loopTime = true;
                clips[i].wrapMode = WrapMode.Loop;
            }
            m.clipAnimations = clips;
        }
    }
}
