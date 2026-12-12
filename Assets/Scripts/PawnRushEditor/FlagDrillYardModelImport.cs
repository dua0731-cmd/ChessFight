using UnityEditor;
using UnityEngine;

namespace ChessFight.PawnRush.Editor
{
    // Import settings for the flag drill yard's models (12-12, FlagDrillYardDressing): every FBX under
    // Resources/FlagDrillYard/Models keeps metres (Blender's FBX unit, no file scale) and gets no colliders (the builder keeps
    // its own); a rigged one (<name>_rigged.fbx, ArtSource/PawnRush/FlagDrillYard/Rig/fdy_rig.py) comes in as a Legacy
    // animation so FlagDrillYardDressing can play its clips by name on hundreds of copies without an animator controller,
    // every clip looping.
    public sealed class FlagDrillYardModelImport : AssetPostprocessor
    {
        const string Folder = "Assets/Resources/FlagDrillYard/Models/";

        static bool Ours(string path) => path.Replace('\\', '/').StartsWith(Folder, System.StringComparison.Ordinal);
        static bool Rigged(string path) => path.EndsWith("_rigged.fbx", System.StringComparison.OrdinalIgnoreCase);

        void OnPreprocessModel()
        {
            if (!Ours(assetPath) || !(assetImporter is ModelImporter m)) return;
            m.useFileScale = true;
            m.addCollider = false;
            m.importCameras = false;
            m.importLights = false;
            if (Rigged(assetPath))
            {
                m.animationType = ModelImporterAnimationType.Legacy;
                m.importAnimation = true;
            }
            else
            {
                m.animationType = ModelImporterAnimationType.None;
                m.importAnimation = false;
            }
        }

        void OnPreprocessAnimation()
        {
            if (!Ours(assetPath) || !Rigged(assetPath) || !(assetImporter is ModelImporter m)) return;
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
