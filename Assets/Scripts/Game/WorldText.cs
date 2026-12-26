using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.Game
{
    // The material for words that stand in the world (TextMesh). A font's own material draws both faces and over everything:
    // from behind such a word reads mirrored, and it shows through every wall in between. The flag drill yard got a material
    // that draws the front face only and is hidden by what stands before it (R1080 12-13); since R1192 every assembly can take
    // it from here - the royal library's score boards and typewriter showed through the walls of the way into it.
    //  - `reach`: the words are still drawn through what stands less than this before them (m), for letters that lie in the
    //    face of a model or a little behind it. 0: hidden by anything.
    //  - The font's texture is made anew as glyphs come in (a dynamic font): the materials follow it.
    public static class WorldText
    {
        public const string ShaderPath = "FlagDrillYard/Shaders/FDY_SignText";
        static readonly int Reach = Shader.PropertyToID("_Reach");
        static readonly Dictionary<(Font, float), Material> made = new Dictionary<(Font, float), Material>();
        static Shader shader;
        static bool listening;

        // The material of a font's words, or null (keep the font's own): the shader is not there.
        public static Material For(Font font, float reach = 0f)
        {
            if (font == null) return null;
            if (made.TryGetValue((font, reach), out var m) && m != null) return m;
            if (shader == null) shader = Resources.Load<Shader>(ShaderPath);
            if (shader == null || !shader.isSupported)
            {
                Debug.LogWarning("WorldText: no " + ShaderPath + " - the signs keep the font's material.");
                return null;
            }
            m = new Material(shader) { name = "World text (" + font.name + ")", hideFlags = HideFlags.DontSave };
            if (font.material != null) m.mainTexture = font.material.mainTexture;
            m.SetFloat(Reach, reach);
            made[(font, reach)] = m;
            if (!listening) { Font.textureRebuilt += Rebuilt; listening = true; }
            return m;
        }

        static void Rebuilt(Font font)
        {
            if (font == null || font.material == null) return;
            foreach (var one in made)
                if (one.Key.Item1 == font && one.Value != null) one.Value.mainTexture = font.material.mainTexture;
        }
    }
}
