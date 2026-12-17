using UnityEditor;
using UnityEngine;

namespace ChessFight.PawnRush.Editor
{
    // Import settings for the knight stables' models (12-12, KnightStablesDressing): every FBX under
    // Resources/KnightStables/Models keeps metres (Blender's FBX unit, no file scale) and gets no colliders, cameras, lights
    // or animation (the builder keeps its own colliders); the local 3D kit's textures beside it come in as what they are -
    // <...>_Normal a normal map, <...>_MetallicSmoothness linear data.
    public sealed class KnightStablesModelImport : AssetPostprocessor
    {
        const string Folder = "Assets/Resources/KnightStables/Models/";

        static bool Ours(string path) => path.Replace('\\', '/').StartsWith(Folder, System.StringComparison.Ordinal);

        // R1072 Z3 (12-13): a rigged person (<name>_rigged.fbx, the flag yard's rig via Rules/Z3/people/z3_r1072_rig.py)
        // comes in as a Legacy animation, every clip looping, as FlagDrillYardModelImport does; KnightStablesDressing plays
        // its "idle".
        static bool Rigged(string path) => path.EndsWith("_rigged.fbx", System.StringComparison.OrdinalIgnoreCase);

        public override uint GetVersion() => 3;   // 2: meshes readable; 3: rigged people animated

        void OnPreprocessModel()
        {
            if (!Ours(assetPath) || !(assetImporter is ModelImporter m)) return;
            m.useFileScale = true;
            m.addCollider = false;
            m.importCameras = false;
            m.importLights = false;
            bool rigged = Rigged(assetPath);
            m.animationType = rigged ? ModelImporterAnimationType.Legacy : ModelImporterAnimationType.None;
            m.importAnimation = rigged;
            m.isReadable = true;   // KnightStablesDressing reads the meshes to see which grey-box pieces they cover (12-12)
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

        void OnPreprocessTexture()
        {
            if (!Ours(assetPath) || !(assetImporter is TextureImporter t)) return;
            string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            if (name.EndsWith("_Normal", System.StringComparison.Ordinal)) t.textureType = TextureImporterType.NormalMap;
            else if (name.EndsWith("_MetallicSmoothness", System.StringComparison.Ordinal)) t.sRGBTexture = false;
        }
    }
}
