using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1080 12-13 (Z1), the user: "출구 문 위 글씨가 뒤집혀 보이는 것도 고칠까요?" - "네, 고쳐". Every word in the yard
    // (the builder's TextMesh signs: the title over the barracks gate, the six "N. 장소: 할 일" signs, the exit sign) is
    // drawn with the font's own material, which draws both faces and, in the world, does not test depth: from behind a
    // sign read mirrored, and from either side it showed through the stone in front of it. Here each word gets
    // FDY_SignText instead: its front face only (the side it is read from, TextMesh's -z) and hidden by whatever stands
    // in front of it. From behind a sign shows nothing; no sign here is meant to be read from both sides (each is turned
    // to whoever comes to it), so none gets a second, turned copy. Wording, place and size are the builder's.
    //  - Laid by the dressing (FlagDrillYardDressing.OneSidedWords: Play, and the validation's dressed run), on every
    //    TextMesh under the section, whichever zone made it. A material made here, never saved into the prefab.
    //  - The font texture can be rebuilt as new glyphs come in (a dynamic font, another language through SignText): the
    //    materials follow it (Font.textureRebuilt).
    public sealed partial class FlagDrillYardDressing
    {
        static readonly Action<FlagDrillYardDressing> OneSidedWords = d => FlagDrillYardText.OneSided(d.transform);
    }

    public static class FlagDrillYardText
    {
        public const string ShaderPath = "FlagDrillYard/Shaders/FDY_SignText";
        static readonly Dictionary<Font, Material> made = new Dictionary<Font, Material>();
        static Shader shader;
        static bool listening;

        // Swaps every TextMesh under `root` onto the one-sided material of its font; returns how many.
        public static int OneSided(Transform root)
        {
            if (root == null) return 0;
            int n = 0;
            foreach (var text in root.GetComponentsInChildren<TextMesh>(true))
            {
                var r = text.GetComponent<MeshRenderer>();
                var m = For(text.font);
                if (r == null || m == null) continue;
                r.sharedMaterial = m;
                n++;
            }
            return n;
        }

        // The one-sided, depth-tested material of a font, or null (keep the font's own): other maps' words use it too
        // (YardKit.Label, and the mini-games' in a section's court: PalaceTextBinding).
        public static Material For(Font font)
        {
            if (font == null) return null;
            if (made.TryGetValue(font, out var m) && m != null) return m;
            if (shader == null) shader = Resources.Load<Shader>(ShaderPath);
            if (shader == null || !shader.isSupported)
            {
                Debug.LogWarning("FlagDrillYardText: no " + ShaderPath + " - the signs keep the font's material.");
                return null;
            }
            m = new Material(shader) { name = "FDY sign text (" + font.name + ")", hideFlags = HideFlags.DontSave };
            if (font.material != null) m.mainTexture = font.material.mainTexture;
            made[font] = m;
            if (!listening) { Font.textureRebuilt += Rebuilt; listening = true; }
            return m;
        }

        static void Rebuilt(Font font)
        {
            if (font != null && font.material != null && made.TryGetValue(font, out var m) && m != null)
                m.mainTexture = font.material.mainTexture;
        }
    }
}
