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

        // R1080 12-13: a rigged person exported with lighter copies (fdy_rig.py "lod": <asset>_LOD0, _LOD1, _LOD2) comes in
        // with an LODGroup Unity makes from those names; set when each copy takes over. A 1.7 m recruit fills 15 % of
        // the screen's height at about 11 m (the full mesh nearer), 5 % at about 30 m (a third of the triangles nearer),
        // the tenth beyond; only a figure smaller than 0.6 % (hundreds of metres off) is not drawn.
        static readonly float[] LodSwitch = { 0.15f, 0.05f, 0.006f };

        void OnPostprocessModel(GameObject root)
        {
            if (!Ours(assetPath) || !root.TryGetComponent<LODGroup>(out var group)) return;
            var lods = group.GetLODs();
            for (int i = 0; i < lods.Length; i++)
                lods[i].screenRelativeTransitionHeight = i < LodSwitch.Length ? LodSwitch[i] : LodSwitch[LodSwitch.Length - 1] * Mathf.Pow(0.5f, i - LodSwitch.Length + 1);
            group.SetLODs(lods);
        }
    }
}
