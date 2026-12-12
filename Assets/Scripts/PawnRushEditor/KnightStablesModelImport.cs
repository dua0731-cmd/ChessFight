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

        public override uint GetVersion() => 2;   // 2: meshes readable

        void OnPreprocessModel()
        {
            if (!Ours(assetPath) || !(assetImporter is ModelImporter m)) return;
            m.useFileScale = true;
            m.addCollider = false;
            m.importCameras = false;
            m.importLights = false;
            m.animationType = ModelImporterAnimationType.None;
            m.importAnimation = false;
            m.isReadable = true;   // KnightStablesDressing reads the meshes to see which grey-box pieces they cover (12-12)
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
